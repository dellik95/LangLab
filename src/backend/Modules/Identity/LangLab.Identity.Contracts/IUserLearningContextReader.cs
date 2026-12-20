namespace LangLab.Identity.Contracts;

public sealed record UserLearningContext(
    string Timezone,
    string ActiveTargetLanguage,
    int DailyGoalPoints,
    string LevelCode = "A1",
    IReadOnlyList<string>? Goals = null,
    IReadOnlyList<string>? Interests = null);

public interface IUserLearningContextReader
{
    Task<UserLearningContext> GetAsync(
        Guid userId,
        string? targetLanguageOverride = null,
        CancellationToken cancellationToken = default);
}
