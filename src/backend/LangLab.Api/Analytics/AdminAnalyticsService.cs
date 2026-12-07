using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Analytics;

public sealed record AnalyticsKpiDto(
    string Key,
    double Value,
    double PreviousValue,
    double? DeltaPercent);

public sealed record DailySeriesPointDto(
    string Date,
    int Registrations,
    int ActiveLearners,
    int CompletedLessons,
    int CompletedPractice);

public sealed record CefrCohortDto(
    string LevelCode,
    int? Count,
    bool Suppressed,
    double? SharePercent);

public sealed record TopCourseAnalyticsDto(
    Guid CourseId,
    string Slug,
    string Title,
    string TargetLanguage,
    string LevelCode,
    int Enrollments,
    int CompletedLessonsCount,
    int PublishedLessonsCount,
    int CompletionRatePercent);

public sealed record AiAgentUsageSummaryDto(
    string AgentKey,
    int Requests,
    long TotalTokens,
    decimal EstimatedCostUsd,
    double AverageLatencyMs);

public sealed record AdminAnalyticsOverviewDto(
    string Period,
    int PeriodDays,
    string TargetLanguage,
    int SuppressionThreshold,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<AnalyticsKpiDto> Kpis,
    IReadOnlyList<DailySeriesPointDto> DailySeries,
    IReadOnlyList<CefrCohortDto> CefrDistribution,
    IReadOnlyList<TopCourseAnalyticsDto> TopCourses,
    IReadOnlyList<AiAgentUsageSummaryDto> AiByAgent);

/// <summary>
/// Cross-module read-only analytics aggregator (#44 [O01]) placed in LangLab.Api
/// (composition root, following PrivacyDataRequestService) to preserve strict module isolation.
/// Implements GDPR cohort suppression for counts &lt; 5.
/// </summary>
public sealed class AdminAnalyticsService(
    IdentityDbContext identityDb,
    ContentDbContext contentDb,
    AiDbContext aiDb,
    BillingDbContext billingDb,
    IClock clock)
{
    public const int CohortSuppressionThreshold = 5;

    public async Task<AdminAnalyticsOverviewDto> GetOverviewAsync(
        string? period,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var days = period?.Trim().ToLowerInvariant() switch
        {
            "7d" => 7,
            "90d" => 90,
            _ => 30
        };
        var normalizedPeriod = $"{days}d";
        LanguageCode? langCodeFilter = null;
        if (!string.IsNullOrWhiteSpace(targetLanguage) && !targetLanguage.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var parsed = LanguageCode.Create(targetLanguage);
            if (parsed.Value is LanguageCode validLang)
            {
                langCodeFilter = validLang;
            }
        }
        var langFilter = langCodeFilter?.Value;

        var nowUtc = clock.UtcNow;
        var currentStart = nowUtc.Date.AddDays(-(days - 1));
        var currentStartOffset = new DateTimeOffset(currentStart, TimeSpan.Zero);
        var prevStartOffset = currentStartOffset.AddDays(-days);

        // 1. Users & Registrations
        var usersQuery = identityDb.Users.AsNoTracking().Where(u => u.Status != UserStatus.Deleted);
        var totalUsers = await usersQuery.CountAsync(cancellationToken);
        var newUsersCurrent = await usersQuery.CountAsync(u => u.CreatedAtUtc >= currentStartOffset, cancellationToken);
        var newUsersPrev = await usersQuery.CountAsync(u => u.CreatedAtUtc >= prevStartOffset && u.CreatedAtUtc < currentStartOffset, cancellationToken);

        var registrationDates = await usersQuery
            .Where(u => u.CreatedAtUtc >= currentStartOffset)
            .Select(u => u.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        // 2. Learning Activities & Practice Sessions
        var activitiesBase = contentDb.LearningActivities.AsNoTracking().AsQueryable();
        if (langCodeFilter.HasValue)
        {
            activitiesBase = activitiesBase.Where(a => a.TargetLanguage == langCodeFilter.Value);
        }

        var currentActivities = await activitiesBase
            .Where(a => a.OccurredAtUtc >= currentStartOffset)
            .Select(a => new { a.UserId, a.OccurredAtUtc, a.Kind })
            .ToListAsync(cancellationToken);

        var prevActiveLearners = await activitiesBase
            .Where(a => a.OccurredAtUtc >= prevStartOffset && a.OccurredAtUtc < currentStartOffset)
            .Select(a => a.UserId)
            .Distinct()
            .CountAsync(cancellationToken);

        var currentActiveLearners = currentActivities.Select(a => a.UserId).Distinct().Count();
        var completedLessonsCurrent = currentActivities.Count(a => a.Kind == LearningActivityKind.LessonCompleted);
        var completedLessonsPrev = await activitiesBase
            .CountAsync(a => a.OccurredAtUtc >= prevStartOffset && a.OccurredAtUtc < currentStartOffset && a.Kind == LearningActivityKind.LessonCompleted, cancellationToken);

        var sessionsBase = contentDb.ExerciseSessions.AsNoTracking().Where(s => s.Status == ExerciseSessionStatus.Completed);
        if (langCodeFilter.HasValue)
        {
            sessionsBase = sessionsBase.Where(s => s.TargetLanguage == langCodeFilter.Value);
        }

        var currentSessions = await sessionsBase
            .Where(s => s.CompletedAtUtc >= currentStartOffset)
            .Select(s => new { s.CompletedAtUtc, s.ScorePercent })
            .ToListAsync(cancellationToken);

        var prevPracticeCount = await sessionsBase
            .CountAsync(s => s.CompletedAtUtc >= prevStartOffset && s.CompletedAtUtc < currentStartOffset, cancellationToken);

        var avgPracticeScore = currentSessions.Count == 0
            ? 0.0
            : Math.Round(currentSessions.Average(s => s.ScorePercent), 1);

        // 3. AI Usage & Cost
        var aiBase = aiDb.AiExecutionLogs.AsNoTracking().AsQueryable();
        if (langFilter is not null)
        {
            aiBase = aiBase.Where(l => l.TargetLanguage == langFilter);
        }

        var currentAiLogs = await aiBase
            .Where(l => l.CreatedAtUtc >= currentStartOffset)
            .Select(l => new { l.AgentKey, l.InputTokens, l.OutputTokens, l.CostUsd, l.DurationMs })
            .ToListAsync(cancellationToken);

        var prevAiCount = await aiBase
            .CountAsync(l => l.CreatedAtUtc >= prevStartOffset && l.CreatedAtUtc < currentStartOffset, cancellationToken);

        var totalAiCost = Math.Round(currentAiLogs.Sum(l => l.CostUsd), 4);

        var aiByAgent = currentAiLogs
            .GroupBy(l => l.AgentKey)
            .Select(g => new AiAgentUsageSummaryDto(
                g.Key,
                g.Count(),
                g.Sum(x => (long)x.InputTokens + x.OutputTokens),
                Math.Round(g.Sum(x => x.CostUsd), 4),
                Math.Round(g.Average(x => x.DurationMs), 1)))
            .OrderByDescending(x => x.Requests)
            .ToArray();

        // 4. Daily Time Series
        var dailyPoints = new List<DailySeriesPointDto>(days);
        for (var i = 0; i < days; i++)
        {
            var day = DateOnly.FromDateTime(currentStart.AddDays(i));
            var dayRegs = registrationDates.Count(d => DateOnly.FromDateTime(d.UtcDateTime) == day);
            var dayActs = currentActivities.Where(a => DateOnly.FromDateTime(a.OccurredAtUtc.UtcDateTime) == day).ToArray();
            var dayPractice = currentSessions.Count(s => s.CompletedAtUtc.HasValue && DateOnly.FromDateTime(s.CompletedAtUtc.Value.UtcDateTime) == day);

            dailyPoints.Add(new DailySeriesPointDto(
                day.ToString("yyyy-MM-dd"),
                dayRegs,
                dayActs.Select(a => a.UserId).Distinct().Count(),
                dayActs.Count(a => a.Kind == LearningActivityKind.LessonCompleted),
                dayPractice));
        }

        // 5. CEFR Distribution with GDPR n < 5 cohort suppression (#44)
        var lpQuery = identityDb.UserLanguageProfiles.AsNoTracking().AsQueryable();
        if (langCodeFilter.HasValue)
        {
            lpQuery = lpQuery.Where(lp => lp.TargetLanguage == langCodeFilter.Value);
        }

        var rawLevelCounts = await lpQuery
            .Where(lp => lp.LevelCode != null && lp.LevelCode != "")
            .GroupBy(lp => lp.LevelCode!)
            .Select(g => new { Level = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var totalLevelProfiles = rawLevelCounts.Sum(x => x.Count);
        string[] cefrOrder = ["A1", "A2", "B1", "B2", "C1", "C2"];
        var cefrDistribution = cefrOrder
            .Select(lvl =>
            {
                var rawCount = rawLevelCounts.FirstOrDefault(x => x.Level.Equals(lvl, StringComparison.OrdinalIgnoreCase))?.Count ?? 0;
                var suppressed = rawCount > 0 && rawCount < CohortSuppressionThreshold;
                double? share = suppressed || totalLevelProfiles == 0
                    ? null
                    : Math.Round(rawCount * 100.0 / totalLevelProfiles, 1);
                return new CefrCohortDto(lvl, suppressed ? null : rawCount, suppressed, share);
            })
            .ToArray();

        // 6. Top Courses (lightweight projection without pulling lesson text/JSON blobs; sorted after enrollment counts)
        var coursesQuery = contentDb.Courses
            .AsNoTracking()
            .Where(c => c.Status == PublicationStatus.Published);

        if (langCodeFilter.HasValue)
        {
            coursesQuery = coursesQuery.Where(c => c.TargetLanguage == langCodeFilter.Value);
        }

        var courses = await coursesQuery
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.Title,
                c.TargetLanguage,
                c.LevelCode,
                PublishedLessonIds = c.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .SelectMany(m => m.Lessons)
                    .Where(l => l.Status == PublicationStatus.Published)
                    .Select(l => l.Id)
                    .ToArray()
            })
            .ToListAsync(cancellationToken);

        var courseIds = courses.Select(c => c.Id).ToArray();
        var enrollmentCounts = courseIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await contentDb.CourseEnrollments
                .AsNoTracking()
                .Where(e => courseIds.Contains(e.CourseId))
                .GroupBy(e => e.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId, x => x.Count, cancellationToken);

        var allLessonIds = courses.SelectMany(c => c.PublishedLessonIds).ToArray();
        var lessonCompletions = allLessonIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await contentDb.LessonProgresses
                .AsNoTracking()
                .Where(lp => lp.IsCompleted && allLessonIds.Contains(lp.LessonId))
                .GroupBy(lp => lp.LessonId)
                .Select(g => new { LessonId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.LessonId, x => x.Count, cancellationToken);

        var topCourses = courses.Select(c =>
        {
            var enrollments = enrollmentCounts.GetValueOrDefault(c.Id, 0);
            var completedTotal = c.PublishedLessonIds.Sum(id => lessonCompletions.GetValueOrDefault(id, 0));
            var denom = Math.Max(1, enrollments * Math.Max(1, c.PublishedLessonIds.Length));
            var rate = enrollments == 0 ? 0 : Math.Min(100, (int)Math.Round(completedTotal * 100.0 / denom));

            return new TopCourseAnalyticsDto(
                c.Id,
                c.Slug,
                c.Title,
                c.TargetLanguage.Value,
                c.LevelCode,
                enrollments,
                completedTotal,
                c.PublishedLessonIds.Length,
                rate);
        })
        .OrderByDescending(c => c.Enrollments)
        .ThenByDescending(c => c.CompletedLessonsCount)
        .Take(6)
        .ToArray();

        // 6. Billing Revenue & Paid Subscriptions (#7 / #44)
        var activePaidSubscriptions = await billingDb.Subscriptions
            .AsNoTracking()
            .CountAsync(s => s.Status == SubscriptionStatus.Active, cancellationToken);

        var periodRevenueCents = await billingDb.Invoices
            .AsNoTracking()
            .Where(i => i.IssuedAtUtc >= currentStartOffset)
            .SumAsync(i => (long?)i.TotalCents, cancellationToken) ?? 0;

        var prevRevenueCents = await billingDb.Invoices
            .AsNoTracking()
            .Where(i => i.IssuedAtUtc >= prevStartOffset && i.IssuedAtUtc < currentStartOffset)
            .SumAsync(i => (long?)i.TotalCents, cancellationToken) ?? 0;

        var kpis = new AnalyticsKpiDto[]
        {
            new("totalUsers", totalUsers, Math.Max(0, totalUsers - newUsersCurrent), ComputeDelta(newUsersCurrent, newUsersPrev)),
            new("newUsers", newUsersCurrent, newUsersPrev, ComputeDelta(newUsersCurrent, newUsersPrev)),
            new("activeLearners", currentActiveLearners, prevActiveLearners, ComputeDelta(currentActiveLearners, prevActiveLearners)),
            new("completedLessons", completedLessonsCurrent, completedLessonsPrev, ComputeDelta(completedLessonsCurrent, completedLessonsPrev)),
            new("completedPractice", currentSessions.Count, prevPracticeCount, ComputeDelta(currentSessions.Count, prevPracticeCount)),
            new("aiRequests", currentAiLogs.Count, prevAiCount, ComputeDelta(currentAiLogs.Count, prevAiCount)),
            new("aiCostUsd", (double)totalAiCost, 0, null),
            new("avgPracticeScore", avgPracticeScore, 0, null),
            new("paidSubscriptions", activePaidSubscriptions, 0, null),
            new("billingRevenueEur", Math.Round(periodRevenueCents / 100.0, 2), Math.Round(prevRevenueCents / 100.0, 2), ComputeDelta(periodRevenueCents, prevRevenueCents))
        };

        return new AdminAnalyticsOverviewDto(
            normalizedPeriod,
            days,
            langFilter ?? "all",
            CohortSuppressionThreshold,
            nowUtc,
            kpis,
            dailyPoints,
            cefrDistribution,
            topCourses,
            aiByAgent);
    }

    private static double? ComputeDelta(double current, double previous)
    {
        if (previous <= 0)
        {
            return current > 0 ? 100.0 : 0.0;
        }

        return Math.Round(((current - previous) / previous) * 100.0, 1);
    }
}
