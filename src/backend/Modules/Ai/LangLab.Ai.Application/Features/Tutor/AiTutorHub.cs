using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace LangLab.Ai.Application.Features.Tutor;

public sealed record AiStreamChunk(
    string Type,
    string? Delta = null,
    SendTutorMessageResponse? Response = null,
    string? ErrorCode = null,
    string? ErrorMessage = null);

[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class AiTutorHub(
    SendMessageCommandHandler tutorHandler,
    IFeatureAccessPipeline featureAccess) : Hub
{
    public const string HubRoute = "/hubs/ai";
    private const string ChunkTypeError = "error";
    private const string ChunkTypeDelta = "delta";
    private const string ChunkTypeCompleted = "completed";
    private const string UnauthorizedErrorCode = "auth.unauthorized";
    private const int StreamChunkDelayMs = 18;
    private const int StreamChunkTargetChars = 18;

    public async IAsyncEnumerable<AiStreamChunk> StreamReply(
        Guid conversationId,
        string content,
        string? clientMessageId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var userIdClaim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            yield return new AiStreamChunk(ChunkTypeError, ErrorCode: UnauthorizedErrorCode, ErrorMessage: "Unauthorized.");
            yield break;
        }

        var access = await featureAccess.EvaluateAsync(
            new FeatureAccessContext(
                userId,
                RequiredFeature: EntitlementKeys.AiTutor,
                QuotaResource: QuotaResourceKeys.AiTokens,
                QuotaScope: AiAgentKeys.Tutor),
            cancellationToken);
        if (!access.IsAllowed && access.Denial is not null)
        {
            yield return new AiStreamChunk(
                ChunkTypeError,
                ErrorCode: access.Denial.ErrorCode,
                ErrorMessage: access.Denial.Message);
            yield break;
        }

        var traceId = Context.ConnectionId;
        var outcome = await tutorHandler.HandleAsync(
            userId,
            conversationId,
            new SendTutorMessageRequest(content, clientMessageId ?? Guid.NewGuid().ToString("N")),
            traceId,
            cancellationToken);

        if (outcome.Value is DomainFailure failure)
        {
            yield return new AiStreamChunk(ChunkTypeError, ErrorCode: failure.GetCode(), ErrorMessage: failure.GetMessage());
            yield break;
        }

        var response = (SendTutorMessageResponse)outcome.Value;
        var fullReply = response.AssistantMessage.Content ?? string.Empty;

        var tokens = SplitIntoStreamChunks(fullReply);
        foreach (var token in tokens)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                yield break;
            }

            yield return new AiStreamChunk(ChunkTypeDelta, Delta: token);
            await Task.Delay(StreamChunkDelayMs, cancellationToken);
        }

        if (!cancellationToken.IsCancellationRequested)
        {
            yield return new AiStreamChunk(ChunkTypeCompleted, Response: response);
        }
    }

    private static IReadOnlyList<string> SplitIntoStreamChunks(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var chunks = new List<string>();
        var words = text.Split(' ');
        var buffer = new StringBuilder();

        for (var i = 0; i < words.Length; i++)
        {
            if (buffer.Length > 0)
            {
                buffer.Append(' ');
            }

            buffer.Append(words[i]);
            if (buffer.Length >= StreamChunkTargetChars || i == words.Length - 1)
            {
                if (i < words.Length - 1)
                {
                    buffer.Append(' ');
                }

                chunks.Add(buffer.ToString());
                buffer.Clear();
            }
        }

        return chunks;
    }
}
