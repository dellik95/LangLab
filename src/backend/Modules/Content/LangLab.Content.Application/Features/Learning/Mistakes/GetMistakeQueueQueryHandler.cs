using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Mistakes.SmartMistakesRules;

namespace LangLab.Content.Application.Features.Learning.Mistakes;

public sealed class GetMistakeQueueQueryHandler(IMistakeRepository mistakeRepository)
{
    public async Task<MistakesQueueDto> HandleAsync(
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
}
