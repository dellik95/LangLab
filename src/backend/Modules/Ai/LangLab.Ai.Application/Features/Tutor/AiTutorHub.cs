using System.Runtime.CompilerServices;
using System.Security.Claims;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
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
    IEntitlementChecker entitlementChecker) : Hub
{
    public const string HubRoute = "/hubs/ai";

    public async IAsyncEnumerable<AiStreamChunk> StreamReply(
        Guid conversationId,
        string content,
        string? clientMessageId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var userIdClaim = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            yield return new AiStreamChunk("error", ErrorCode: "auth.unauthorized", ErrorMessage: "Unauthorized.");
            yield break;
        }

        var entitlement = await entitlementChecker.CheckAsync(userId, EntitlementKeys.AiTutor, cancellationToken);
        if (!entitlement.IsAllowed)
        {
            yield return new AiStreamChunk("error", ErrorCode: "entitlement.denied", ErrorMessage: "AI Tutor requires an active plan entitlement.");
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
            yield return new AiStreamChunk("error", ErrorCode: failure.GetCode(), ErrorMessage: failure.GetMessage());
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

            yield return new AiStreamChunk("delta", Delta: token);
            await Task.Delay(18, cancellationToken);
        }

        if (!cancellationToken.IsCancellationRequested)
        {
            yield return new AiStreamChunk("completed", Response: response);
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
        var buffer = new System.Text.StringBuilder();

        for (var i = 0; i < words.Length; i++)
        {
            if (buffer.Length > 0)
            {
                buffer.Append(' ');
            }

            buffer.Append(words[i]);
            if (buffer.Length >= 18 || i == words.Length - 1)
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
