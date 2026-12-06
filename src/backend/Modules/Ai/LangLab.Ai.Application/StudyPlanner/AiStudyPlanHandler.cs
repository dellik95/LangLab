using System.Text;
using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.StudyPlanner;

public sealed record RawStudyPlanItemOutput(
    int DayIndex,
    string ActivityType,
    string Title,
    Guid? ContentId,
    int Minutes,
    string Reason);

public sealed record StudyPlanAgentOutput(
    string Rationale,
    IReadOnlyList<RawStudyPlanItemOutput> Items);

public sealed class AiStudyPlanHandler(
    IAgentRunner agentRunner,
    IStudyPlanRepository repository,
    IPublishedLessonCatalogReader catalogReader,
    IClock clock)
{
    private const int PlanDays = 7;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> AllowedActivityTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "lesson", "practice", "vocabulary", "ai_tutor", "roleplay", "grammar"
    };

    public async Task<StudyPlansOverviewDto> GetCurrentAsync(
        Guid userId,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var lang = NormalizeLanguage(targetLanguage);
        var active = await repository.GetActivePlanAsync(userId, lang, cancellationToken);
        var draft = await repository.GetLatestDraftPlanAsync(userId, lang, cancellationToken);
        return new StudyPlansOverviewDto(
            active is not null ? MapPlan(active) : null,
            draft is not null ? MapPlan(draft) : null);
    }

    public async Task<Outcome<StudyPlansOverviewDto>> GenerateAsync(
        Guid userId,
        GenerateStudyPlanRequest request,
        int profileDailyMinutes,
        string? defaultTargetLanguage,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var targetLang = NormalizeLanguage(request.TargetLanguage ?? defaultTargetLanguage);
        if (string.IsNullOrWhiteSpace(targetLang) || targetLang.Length is < 2 or > 10)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        var locale = string.Equals(request.InstructionLocale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
        var levelCode = NormalizeLevel(request.LevelCode);
        var dailyMinutes = Math.Clamp(request.DailyMinutesOverride ?? profileDailyMinutes, 5, 120);
        var focusGoal = (request.FocusGoal ?? string.Empty).Trim();

        // Load ONLY published catalog lessons so unavailable/unpublished courses are rejected (#43)
        var publishedLessons = await catalogReader.GetPublishedLessonsAsync(targetLang, cancellationToken);
        var publishedById = publishedLessons.ToDictionary(l => l.LessonId);

        var catalogMetadata = BuildCatalogMetadata(targetLang, locale, levelCode, dailyMinutes, focusGoal, publishedLessons);

        var nowUtc = clock.UtcNow;
        var requestId = $"study-plan:{userId:N}:{targetLang}:{nowUtc.ToUnixTimeMilliseconds()}";
        if (requestId.Length > AiLimits.RequestIdMaxLength)
        {
            requestId = requestId[..AiLimits.RequestIdMaxLength];
        }

        var promptParams = new PromptRenderParameters(
            TargetLanguage: targetLang,
            TargetVariant: "es-ES",
            InstructionLocale: locale,
            LevelScale: "CEFR",
            LevelCode: levelCode);

        var runOutcome = await agentRunner.RunStructuredAsync<StudyPlanAgentOutput>(
            new AgentRunRequest(
                UserId: userId,
                AgentKey: AiAgentKeys.StudyPlanner,
                RequestId: requestId,
                CorrelationId: traceId,
                PromptParameters: promptParams,
                UserInputLabel: "LEARNER_STUDY_GOAL",
                UntrustedUserText: string.IsNullOrWhiteSpace(focusGoal)
                    ? $"Build a balanced 7-day {targetLang} plan for {levelCode} with {dailyMinutes} min/day."
                    : focusGoal,
                ExtraPromptMetadata: catalogMetadata,
                EstimatedTokens: 1200,
                MaxOutputTokens: 1100),
            schemaValidator: ValidatePlanOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var runResult = (AgentRunResult<StudyPlanAgentOutput>)runOutcome.Value;
        var output = runResult.Output;

        // Validate against published catalog AND enforce strict daily minutes cap per day (#43)
        var fromDate = DateOnly.FromDateTime(nowUtc.UtcDateTime);
        var toDate = fromDate.AddDays(PlanDays - 1);
        var validatedItems = ValidateAndClampSchedule(
            output.Items ?? [],
            publishedById,
            publishedLessons,
            dailyMinutes,
            fromDate,
            locale);

        if (validatedItems.Count == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "studyPlan",
                locale == "en"
                    ? "Generated study plan referenced unavailable materials and could not be scheduled."
                    : "Згенерований план містив недоступні матеріали і не пройшов перевірку каталогу.",
                AiErrorCodes.SchemaValidationFailed);
        }

        var nextVersion = (await repository.GetLatestVersionAsync(userId, targetLang, cancellationToken)) + 1;
        var snapshotJson = JsonSerializer.Serialize(new
        {
            targetLang,
            levelCode,
            dailyMinutes,
            focusGoal,
            publishedLessonCount = publishedLessons.Count
        }, JsonOptions);

        var draft = StudyPlan.CreateDraft(
            ownerUserId: userId,
            targetLanguage: targetLang,
            instructionLocale: locale,
            levelCode: levelCode,
            version: nextVersion,
            dailyMinutesBudget: dailyMinutes,
            fromDate: fromDate,
            toDate: toDate,
            rationale: output.Rationale,
            sourceSnapshotJson: snapshotJson,
            promptVersion: runResult.PromptVersion,
            model: runResult.Model,
            traceId: runResult.TraceId,
            nowUtc: nowUtc);

        await repository.AddPlanAsync(draft, cancellationToken);

        var itemEntities = validatedItems
            .Select(v => StudyPlanItem.Create(
                draft.Id,
                v.ScheduledDate,
                v.DayIndex,
                v.Position,
                v.ActivityType,
                v.Title,
                v.ContentId,
                v.RoutePath,
                v.Minutes,
                v.Reason))
            .ToArray();

        await repository.AddItemsAsync(itemEntities, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        // Existing Active plan remains untouched until the learner explicitly accepts this Draft (#43)
        var active = await repository.GetActivePlanAsync(userId, targetLang, cancellationToken);
        return new StudyPlansOverviewDto(
            active is not null ? MapPlan(active) : null,
            MapPlan(draft, itemEntities));
    }

    public async Task<Outcome<StudyPlansOverviewDto>> AcceptAsync(
        Guid userId,
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        var plan = await repository.FindPlanByIdAsync(planId, includeItems: true, cancellationToken);
        if (plan is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.StudyPlanNotFound,
                "Study plan was not found.");
        }

        if (plan.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.StudyPlanForbidden,
                "You do not have access to this study plan.");
        }

        if (plan.State == StudyPlanState.Active)
        {
            var latestDraft = await repository.GetLatestDraftPlanAsync(userId, plan.TargetLanguage, cancellationToken);
            return new StudyPlansOverviewDto(
                MapPlan(plan),
                latestDraft is not null ? MapPlan(latestDraft) : null);
        }

        if (plan.State == StudyPlanState.Superseded)
        {
            return (DomainFailure)new ConflictFailure(
                AiErrorCodes.StudyPlanInvalidState,
                "Superseded study plans cannot be re-accepted. Generate a new draft plan instead.");
        }

        var currentActive = await repository.GetActivePlanAsync(userId, plan.TargetLanguage, cancellationToken);
        if (currentActive is not null && currentActive.Id != plan.Id)
        {
            currentActive.Supersede();
        }

        plan.Accept(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return new StudyPlansOverviewDto(MapPlan(plan), DraftPlan: null);
    }

    public async Task<Outcome<StudyPlanItemDto>> ToggleItemAsync(
        Guid userId,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var found = await repository.FindPlanItemByIdAsync(itemId, cancellationToken);
        if (found is null)
        {
            return (DomainFailure)new NotFoundFailure(
                AiErrorCodes.StudyPlanNotFound,
                "Study plan item was not found.");
        }

        var (plan, item) = found.Value;
        if (plan.OwnerUserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(
                AiErrorCodes.StudyPlanForbidden,
                "You do not have access to this study plan item.");
        }

        item.ToggleCompleted(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return MapItem(item);
    }

    /// <summary>
    /// Enforces both #43 invariants:
    /// 1) Lesson items referencing unpublished/non-existent lesson IDs are rejected.
    /// 2) Sum of planned minutes for every single day is strictly <= dailyMinutesBudget.
    /// </summary>
    public static IReadOnlyList<ValidatedPlanItem> ValidateAndClampSchedule(
        IReadOnlyList<RawStudyPlanItemOutput> rawItems,
        IReadOnlyDictionary<Guid, PublishedLessonRefDto> publishedById,
        IReadOnlyList<PublishedLessonRefDto> publishedCatalog,
        int dailyMinutesBudget,
        DateOnly fromDate,
        string locale)
    {
        var validated = new List<ValidatedPlanItem>();
        var minutesPerDay = new Dictionary<int, int>();
        var positionPerDay = new Dictionary<int, int>();

        foreach (var raw in rawItems.OrderBy(i => i.DayIndex))
        {
            var dayIndex = Math.Clamp(raw.DayIndex, 1, PlanDays);
            var type = AllowedActivityTypes.Contains(raw.ActivityType?.Trim() ?? string.Empty)
                ? raw.ActivityType!.Trim().ToLowerInvariant()
                : "practice";

            Guid? contentId = null;
            string routePath;
            var title = (raw.Title ?? string.Empty).Trim();

            if (type == "lesson")
            {
                // Strict catalog verification: reject unavailable/unpublished lesson IDs!
                if (raw.ContentId is { } cid)
                {
                    if (!publishedById.TryGetValue(cid, out var published))
                    {
                        continue; // Reject unavailable course/lesson!
                    }
                    contentId = published.LessonId;
                    routePath = $"/app/lessons/{published.LessonId}";
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        title = published.LessonTitle;
                    }
                }
                else if (publishedCatalog.Count > 0)
                {
                    var fallback = publishedCatalog[(dayIndex - 1) % publishedCatalog.Count];
                    contentId = fallback.LessonId;
                    routePath = $"/app/lessons/{fallback.LessonId}";
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        title = fallback.LessonTitle;
                    }
                }
                else
                {
                    // No published lessons exist -> skip lesson item rather than producing dead link
                    continue;
                }
            }
            else
            {
                routePath = type switch
                {
                    "vocabulary" => "/app/vocabulary",
                    "ai_tutor" => "/app/ai-tutor",
                    "roleplay" => "/app/ai/roleplay",
                    "grammar" => "/app/grammar",
                    _ => "/app/practice"
                };
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                title = locale == "en" ? "Focused Spanish Practice" : "Фокусна практика іспанської";
            }

            var usedMinutes = minutesPerDay.GetValueOrDefault(dayIndex, 0);
            var remainingBudget = dailyMinutesBudget - usedMinutes;
            if (remainingBudget < 3)
            {
                continue; // Day already reached dailyMinutesBudget cap
            }

            var requestedMinutes = Math.Clamp(raw.Minutes, 3, dailyMinutesBudget);
            var clampedMinutes = Math.Min(requestedMinutes, remainingBudget);

            var pos = positionPerDay.GetValueOrDefault(dayIndex, 0) + 1;
            positionPerDay[dayIndex] = pos;
            minutesPerDay[dayIndex] = usedMinutes + clampedMinutes;

            validated.Add(new ValidatedPlanItem(
                ScheduledDate: fromDate.AddDays(dayIndex - 1),
                DayIndex: dayIndex,
                Position: pos,
                ActivityType: type,
                Title: title,
                ContentId: contentId,
                RoutePath: routePath,
                Minutes: clampedMinutes,
                Reason: string.IsNullOrWhiteSpace(raw.Reason)
                    ? (locale == "en" ? "Matched to your CEFR level and daily time goal." : "Підібрано під ваш рівень CEFR та денний ліміт часу.")
                    : raw.Reason.Trim()));
        }

        return validated;
    }

    public sealed record ValidatedPlanItem(
        DateOnly ScheduledDate,
        int DayIndex,
        int Position,
        string ActivityType,
        string Title,
        Guid? ContentId,
        string RoutePath,
        int Minutes,
        string Reason);

    private static bool ValidatePlanOutput(StudyPlanAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.Rationale) && output.Items is { Count: > 0 };

    private static string BuildCatalogMetadata(
        string targetLang,
        string locale,
        string levelCode,
        int dailyMinutes,
        string focusGoal,
        IReadOnlyList<PublishedLessonRefDto> publishedLessons)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Instruction locale for all explanations: {locale}");
        sb.AppendLine($"TARGET_LANGUAGE={targetLang}");
        sb.AppendLine($"LEVEL_CODE={levelCode}");
        sb.AppendLine($"DAILY_MINUTES_BUDGET={dailyMinutes}");
        sb.AppendLine($"FOCUS_GOAL={focusGoal}");
        sb.AppendLine("PUBLISHED_LESSONS:");
        foreach (var l in publishedLessons.Take(12))
        {
            sb.AppendLine($"- {l.LessonId} | {l.LevelCode} | {l.LessonTitle} ({l.EstimatedMinutes}m)");
        }
        return sb.ToString();
    }

    private static StudyPlanDto MapPlan(StudyPlan plan, IReadOnlyList<StudyPlanItem>? explicitItems = null) =>
        new(
            plan.Id,
            plan.TargetLanguage,
            plan.InstructionLocale,
            plan.LevelCode,
            plan.Version,
            plan.DailyMinutesBudget,
            plan.FromDate,
            plan.ToDate,
            plan.State.ToString(),
            plan.Rationale,
            plan.PromptVersion,
            plan.Model,
            plan.TraceId,
            plan.CreatedAtUtc,
            plan.AcceptedAtUtc,
            (explicitItems ?? plan.Items)
                .OrderBy(i => i.DayIndex)
                .ThenBy(i => i.Position)
                .Select(MapItem)
                .ToArray());

    private static StudyPlanItemDto MapItem(StudyPlanItem item) =>
        new(
            item.Id,
            item.ScheduledDate,
            item.DayIndex,
            item.Position,
            item.ActivityType,
            item.Title,
            item.ContentId,
            item.RoutePath,
            item.Minutes,
            item.Reason,
            item.IsCompleted,
            item.CompletedAtUtc);

    private static string NormalizeLanguage(string? lang) =>
        string.IsNullOrWhiteSpace(lang) ? "es" : lang.Trim().ToLowerInvariant();

    private static string NormalizeLevel(string? level)
    {
        var norm = (level ?? "A2").Trim().ToUpperInvariant();
        return norm is "A1" or "A2" or "B1" or "B2" or "C1" or "C2" ? norm : "A2";
    }
}
