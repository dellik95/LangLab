using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Exercises;
using LangLab.Content.Domain.Constants;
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

public sealed class SmartMistakesHandler(
    IMistakeRepository mistakeRepository,
    IExerciseRepository exerciseRepository,
    PracticeSessionHandler practiceSessionHandler,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task RecordPracticeOutcomeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        Guid exerciseId,
        string promptPreview,
        string expectedAnswer,
        string? submittedAnswer,
        bool isCorrect,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var existing = await mistakeRepository.FindAsync(
            userId,
            targetLanguage,
            MistakeSourceType.PracticeExercise,
            exerciseId,
            cancellationToken);

        if (!isCorrect)
        {
            if (existing is null)
            {
                await mistakeRepository.AddAsync(
                    UserMistake.Create(
                        userId,
                        targetLanguage,
                        MistakeSourceType.PracticeExercise,
                        exerciseId,
                        promptPreview,
                        expectedAnswer,
                        submittedAnswer,
                        nowUtc),
                    cancellationToken);
            }
            else
            {
                existing.RecordMistake(promptPreview, expectedAnswer, submittedAnswer, nowUtc);
            }

            await mistakeRepository.SaveChangesAsync(cancellationToken);
        }
        else if (existing is { IsActive: true })
        {
            existing.RecordCorrectReview(nowUtc);
            await mistakeRepository.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task RecordSrsOutcomeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        Guid userWordId,
        string lemma,
        string translation,
        bool failed,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var existing = await mistakeRepository.FindAsync(
            userId,
            targetLanguage,
            MistakeSourceType.SrsCard,
            userWordId,
            cancellationToken);

        if (failed)
        {
            if (existing is null)
            {
                await mistakeRepository.AddAsync(
                    UserMistake.Create(
                        userId,
                        targetLanguage,
                        MistakeSourceType.SrsCard,
                        userWordId,
                        lemma,
                        translation,
                        submittedAnswer: null,
                        nowUtc),
                    cancellationToken);
            }
            else
            {
                existing.RecordMistake(lemma, translation, submittedAnswer: null, nowUtc);
            }

            await mistakeRepository.SaveChangesAsync(cancellationToken);
        }
        else if (existing is { IsActive: true })
        {
            existing.RecordCorrectReview(nowUtc);
            await mistakeRepository.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<MistakesQueueDto> GetQueueAsync(
        Guid userId,
        string targetLanguageCode,
        int limit = 30,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var active = await mistakeRepository.GetActiveByUserAndLanguageAsync(
            userId,
            lang,
            Math.Clamp(limit, 1, 50),
            cancellationToken);

        var totalActive = await mistakeRepository.CountActiveAsync(userId, lang, cancellationToken);
        var masteredCount = await mistakeRepository.CountMasteredAsync(userId, lang, cancellationToken);
        var activePracticeCount = active.Count(m => m.SourceType == MistakeSourceType.PracticeExercise);
        var activeSrsCount = active.Count(m => m.SourceType == MistakeSourceType.SrsCard);

        var items = active
            .Select(m => new UserMistakeDto(
                m.Id,
                m.TargetLanguage.Value,
                m.SourceType,
                m.SourceId,
                m.PromptPreview,
                m.ExpectedAnswer,
                m.LastSubmittedAnswer,
                m.WrongCount,
                m.ConsecutiveCorrectCount,
                MistakeLimits.MasteryRequiredConsecutiveCorrect,
                m.LastMistakeAtUtc))
            .ToArray();

        return new MistakesQueueDto(
            lang.Value,
            totalActive,
            activePracticeCount,
            activeSrsCount,
            masteredCount,
            RecommendMicroSession: totalActive >= MistakeLimits.DashboardRecommendationThreshold,
            items);
    }

    public async Task<Outcome<ExerciseSessionDto>> StartMicroSessionAsync(
        Guid userId,
        string targetLanguageCode,
        int? maxItems = null,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var desiredCount = Math.Clamp(
            maxItems ?? MistakeLimits.MicroSessionMaxItems,
            1,
            MistakeLimits.MicroSessionMaxItems);

        var active = await mistakeRepository.GetActiveByUserAndLanguageAsync(
            userId,
            lang,
            limit: 40,
            cancellationToken);

        var practiceExerciseIds = active
            .Where(m => m.SourceType == MistakeSourceType.PracticeExercise)
            .Select(m => m.SourceId)
            .Distinct()
            .Take(desiredCount)
            .ToArray();

        if (practiceExerciseIds.Length == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.MistakesNoActiveItems,
                "There are no active practice mistakes to review right now.");
        }

        var exercises = await exerciseRepository.GetByIdsWithDetailsAsync(practiceExerciseIds, cancellationToken);
        var orderedExercises = practiceExerciseIds
            .Select(id => exercises.FirstOrDefault(e => e.Id == id))
            .Where(e => e is not null)
            .Cast<Exercise>()
            .ToArray();

        if (orderedExercises.Length == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.MistakesNoActiveItems,
                "No exercises found for your active mistake entries.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        return await practiceSessionHandler.CreateCustomSessionFromExercisesAsync(
            userId,
            lang,
            orderedExercises,
            mode: "mistakes-review",
            nowUtc,
            cancellationToken);
    }

    private static string NormalizeLanguage(string? code) =>
        string.IsNullOrWhiteSpace(code) ? SpanishLanguageSeed.Code : code.Trim().ToLowerInvariant();
}
