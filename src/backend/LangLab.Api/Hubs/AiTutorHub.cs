using System.Runtime.CompilerServices;
using System.Security.Claims;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace LangLab.Api.Hubs;

public sealed record AiStreamChunk(
    string Type,
    string? Delta = null,
    SendTutorMessageResponse? Response = null,
    string? ErrorCode = null,
    string? ErrorMessage = null);

/// <summary>
/// SignalR streaming hub for AI Tutor (#40 [A03]).
/// Authenticates via JWT Bearer (including WebSocket access_token query param),
/// checks AI Tutor entitlement, streams tokens progressively, and honors client cancellation.
/// </summary>
[Authorize(Policy = AuthorizationPolicies.AuthenticatedUser)]
public sealed class AiTutorHub(
    AiTutorHandler tutorHandler,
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
        var outcome = await tutorHandler.SendMessageAsync(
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

        // Stream progressive chunks so the student sees immediate live typing and can cancel mid-stream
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
