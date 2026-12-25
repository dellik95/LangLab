namespace LangLab.Ai.Contracts;

public sealed record ModerationDecision(
    bool IsAllowed,
    string? Category,
    string? UserFriendlyMessage);

public interface IAiContentModerator
{
    Task<ModerationDecision> ModerateInputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default);
    Task<ModerationDecision> ModerateOutputAsync(string text, string instructionLocale, CancellationToken cancellationToken = default);
}
