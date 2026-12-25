using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

internal sealed record MistakeOutcome(
    Guid UserId,
    LanguageCode Language,
    MistakeSourceType Source,
    Guid SourceId,
    string Prompt,
    string Expected,
    string? Submitted,
    bool Failed)
{
    // The caller commits the review together with its attempt or card transition.
    public async Task<bool> StageAsync(IMistakeRepository repository, DateTimeOffset now, CancellationToken ct)
    {
        var existing = await repository.FindAsync(UserId, Language, Source, SourceId, ct);
        var updated = Apply(existing, now);
        if (updated is null) return false;
        if (existing is null) await repository.AddAsync(updated, ct);
        return true;
    }

    private UserMistake? Apply(UserMistake? existing, DateTimeOffset now)
    {
        if (!Failed)
        {
            if (existing is not { IsActive: true }) return null;
            existing.RecordCorrectReview(now);
            return existing;
        }

        if (existing is null)
            return UserMistake.Create(UserId, Language, Source, SourceId, Prompt, Expected, Submitted, now);

        existing.RecordMistake(Prompt, Expected, Submitted, now);
        return existing;
    }
}
