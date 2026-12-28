using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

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
