using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Gamification.GamificationRules;

namespace LangLab.Content.Application.Features.Learning.Gamification;

public sealed class RefreshAchievementsCommandHandler(
    IGamificationRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<AchievementsOverviewDto> HandleAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var localDate = StreakCalculator.ToLocalDate(nowUtc, NormalizeTimezone(preferences.Timezone));

        var metrics = await repository.GetUserMetricsAsync(userId, lang, localDate, cancellationToken);
        var defs = await repository.GetActiveAchievementsAsync(cancellationToken);
        var existing = await repository.GetUserAchievementsAsync(userId, lang, cancellationToken);
        var byAchievementId = existing.ToDictionary(x => x.AchievementId);

        var dirty = false;
        var dtos = new List<UserAchievementDto>(defs.Count);

        foreach (var def in defs.OrderBy(d => d.Position))
        {
            var progress = ResolveMetricValue(def.MetricKey, metrics);
            if (!byAchievementId.TryGetValue(def.Id, out var ua))
            {
                ua = UserAchievement.Create(userId, lang, def.Id, progress, def.TargetValue, def.XpReward, nowUtc);
                await repository.AddUserAchievementAsync(ua, cancellationToken);
                byAchievementId[def.Id] = ua;
                dirty = true;
            }
            else if (progress > ua.ProgressValue || (!ua.IsUnlocked && progress >= def.TargetValue))
            {
                ua.SyncProgress(progress, def.TargetValue, def.XpReward, nowUtc);
                dirty = true;
            }

            var pct = Math.Clamp((int)Math.Round(Math.Min(ua.ProgressValue, def.TargetValue) * 100.0 / def.TargetValue), 0, 100);
            dtos.Add(new UserAchievementDto(
                def.Id,
                def.Code,
                def.Category,
                def.Icon,
                def.TitleUk,
                def.TitleEn,
                def.DescriptionUk,
                def.DescriptionEn,
                Math.Min(ua.ProgressValue, def.TargetValue),
                def.TargetValue,
                pct,
                def.XpReward,
                ua.IsUnlocked,
                ua.UnlockedAtUtc));
        }

        if (dirty)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        var levelXpStep = 150;
        var levelNum = (metrics.TotalXp / levelXpStep) + 1;
        var levelProgress = metrics.TotalXp % levelXpStep;

        return new AchievementsOverviewDto(
            lang.Value,
            metrics.TotalXp,
            metrics.CurrentStreak,
            metrics.LongestStreak,
            levelNum,
            levelProgress,
            levelXpStep,
            dtos.Count(d => d.IsUnlocked),
            dtos.Count,
            dtos);
    }
}
