using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Gamification.GamificationRules;

namespace LangLab.Content.Application.Features.Learning.Gamification;

public sealed class RefreshDailyChallengesCommandHandler(
    IGamificationRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<TodayChallengesDto> HandleAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var localDate = StreakCalculator.ToLocalDate(nowUtc, NormalizeTimezone(preferences.Timezone));

        var metrics = await repository.GetUserMetricsAsync(userId, lang, localDate, cancellationToken);
        var defs = await repository.GetActiveDailyChallengesAsync(cancellationToken);
        var existing = await repository.GetUserDailyChallengesAsync(userId, lang, localDate, cancellationToken);
        var byChallengeId = existing.ToDictionary(c => c.ChallengeId);

        var dirty = false;
        var dtos = new List<DailyChallengeDto>(defs.Count);

        foreach (var def in defs.OrderBy(d => d.Position))
        {
            var progress = ResolveMetricValue(def.MetricKey, metrics);
            if (!byChallengeId.TryGetValue(def.Id, out var udc))
            {
                udc = UserDailyChallenge.Create(userId, lang, def.Id, localDate, progress, def.TargetValue, def.XpReward, nowUtc);
                await repository.AddUserDailyChallengeAsync(udc, cancellationToken);
                byChallengeId[def.Id] = udc;
                dirty = true;
            }
            else if (progress > udc.ProgressValue || (!udc.IsCompleted && progress >= def.TargetValue))
            {
                udc.SyncProgress(progress, def.TargetValue, def.XpReward, nowUtc);
                dirty = true;
            }

            var pct = Math.Clamp((int)Math.Round(Math.Min(udc.ProgressValue, def.TargetValue) * 100.0 / def.TargetValue), 0, 100);
            dtos.Add(new DailyChallengeDto(
                def.Id,
                def.Code,
                def.TitleUk,
                def.TitleEn,
                def.DescriptionUk,
                def.DescriptionEn,
                Math.Min(udc.ProgressValue, def.TargetValue),
                def.TargetValue,
                pct,
                def.XpReward,
                udc.IsCompleted,
                udc.CompletedAtUtc));
        }

        if (dirty)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return new TodayChallengesDto(
            lang.Value,
            localDate,
            dtos.Count(d => d.IsCompleted),
            dtos.Count,
            dtos);
    }
}
