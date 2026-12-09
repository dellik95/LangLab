using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Mistakes;

public interface IMistakeRepository
{
    Task<UserMistake?> FindAsync(
        Guid userId,
        LanguageCode targetLanguage,
        MistakeSourceType sourceType,
        Guid sourceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserMistake>> GetActiveByUserAndLanguageAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default);

    Task<int> CountActiveAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task<int> CountMasteredAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default);

    Task AddAsync(UserMistake mistake, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed record UserMistakeDto(
    Guid Id,
    string TargetLanguage,
    MistakeSourceType SourceType,
    Guid SourceId,
    string PromptPreview,
    string ExpectedAnswer,
    string? LastSubmittedAnswer,
    int WrongCount,
    int ConsecutiveCorrectCount,
    int RequiredCorrectCount,
    DateTimeOffset LastMistakeAtUtc);

public sealed record MistakesQueueDto(
    string TargetLanguage,
    int ActiveCount,
    int ActivePracticeCount,
    int ActiveSrsCount,
    int MasteredCount,
    bool RecommendMicroSession,
    IReadOnlyList<UserMistakeDto> Items);

public sealed record StartMistakesSessionRequest(
    string? TargetLanguage = null,
    int? MaxItems = null);
