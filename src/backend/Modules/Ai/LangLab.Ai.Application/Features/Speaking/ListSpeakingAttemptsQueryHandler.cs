using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed class ListSpeakingAttemptsQueryHandler(
    ISpeechAttemptRepository repository,
    IClock clock)
{
    public async Task<IReadOnlyList<SpeechAttemptSummaryDto>> HandleAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var clamped = Math.Clamp(limit, 1, 50);
        var nowUtc = clock.UtcNow;
        var items = await repository.GetUserAttemptsAsync(userId, clamped, cancellationToken);
        return items.Select(a => MapSummary(a, nowUtc)).ToArray();
    }

    private static SpeechAttemptSummaryDto MapSummary(SpeechAttempt a, DateTimeOffset nowUtc) =>
        new(
            a.Id,
            a.TargetLanguage,
            a.LevelCode,
            a.ExpectedText,
            a.Transcript,
            a.HasSpeechAnalysis ? a.OverallScore : null,
            a.HasActiveAudio(nowUtc),
            a.Status.ToString(),
            a.CreatedAtUtc,
            a.ExpiresAtUtc);
}
