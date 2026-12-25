using LangLab.BuildingBlocks.Domain.Constants;
using System.Text;
using System.Text.Json;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Learning;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using static LangLab.Ai.Application.Features.StudyPlanner.AiStudyPlanRules;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public sealed class GenerateStudyPlanCommandHandler(
    IAgentRunner agentRunner,
    IStudyPlanRepository repository,
    IPublishedLessonCatalogReader catalogReader,
    IClock clock)
{
    private const int PromptLessonLimit = 16;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Outcome<StudyPlansOverviewDto>> HandleAsync(
        Guid userId,
        GenerateStudyPlanRequest request,
        int dailyGoalPoints,
        string? defaultTargetLanguage,
        string traceId,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? profileGoals = null,
        IReadOnlyList<string>? profileInterests = null)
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
        var dailyMinutes = ResolveDailyMinutes(request.DailyMinutesOverride, dailyGoalPoints);
        var focusGoal = (request.FocusGoal ?? string.Empty).Trim();
        var effectiveGoals = LearningGoalCatalog.ResolveEffectiveGoals(profileGoals, profileInterests);
        if (string.IsNullOrWhiteSpace(focusGoal) && effectiveGoals.Count > 0)
        {
            focusGoal = LearningGoalCatalog.FormatGoalsSummary(effectiveGoals, locale);
        }

        // Load ONLY published catalog lessons so unavailable/unpublished courses are rejected (#43)
        var publishedLessons = await catalogReader.GetPublishedLessonsAsync(targetLang, cancellationToken);
        var publishedById = publishedLessons.ToDictionary(l => l.LessonId);

        var prioritizedLessons = PrioritizeLessonsByLevelAndGoals(publishedLessons, levelCode, effectiveGoals);
        var catalogMetadata = BuildCatalogMetadata(targetLang, locale, levelCode, dailyMinutes, focusGoal, effectiveGoals, prioritizedLessons);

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
            prioritizedLessons,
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

    private static bool ValidatePlanOutput(StudyPlanAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.Rationale) && output.Items is { Count: > 0 };

    private static string BuildCatalogMetadata(
        string targetLang,
        string locale,
        string levelCode,
        int dailyMinutes,
        string focusGoal,
        IReadOnlyList<LearningGoal> effectiveGoals,
        IReadOnlyList<PublishedLessonRefDto> publishedLessons)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Instruction locale for all explanations: {locale}");
        sb.AppendLine($"TARGET_LANGUAGE={targetLang}");
        sb.AppendLine($"LEVEL_CODE={levelCode}");
        sb.AppendLine($"DAILY_MINUTES_BUDGET={dailyMinutes}");
        sb.AppendLine($"FOCUS_GOAL={focusGoal}");
        if (effectiveGoals.Count > 0)
        {
            sb.AppendLine($"LEARNER_GOALS={LearningGoalCatalog.FormatGoalsSummary(effectiveGoals, locale)}");
            sb.AppendLine($"LEARNER_TOPICS={LearningGoalCatalog.FormatTopicsSummary(effectiveGoals, locale)}");
        }
        sb.AppendLine("PUBLISHED_LESSONS (prioritized for level and goals):");
        foreach (var l in publishedLessons.Take(PromptLessonLimit))
        {
            sb.AppendLine($"- {l.LessonId} | {l.LevelCode} | {l.LessonTitle} ({l.EstimatedMinutes}m)");
        }
        return sb.ToString();
    }

    private static IReadOnlyList<PublishedLessonRefDto> PrioritizeLessonsByLevelAndGoals(
        IReadOnlyList<PublishedLessonRefDto> lessons,
        string levelCode,
        IReadOnlyList<LearningGoal> effectiveGoals) =>
        lessons
            .OrderByDescending(l => string.Equals(l.LevelCode, levelCode, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(l => LearningGoalCatalog.ScoreRelevance(l.LessonTitle, effectiveGoals))
            .ToArray();

    private static string NormalizeLevel(string? level)
    {
        var norm = (level ?? "A2").Trim().ToUpperInvariant();
        return ProficiencyLevels.IsCefr(norm) ? norm : AiLearningDefaults.Level;
    }
}
