using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Exercises;

public sealed class PracticeSessionHandler(
    IExerciseRepository repository,
    ExerciseGradingService gradingService,
    StudentProgressHandler progressHandler,
    TimeProvider? timeProvider = null,
    IMistakeRepository? mistakeRepository = null,
    IAiExerciseGrader? aiExerciseGrader = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<PracticeOverviewDto> GetOverviewAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(preferences.ActiveTargetLanguage);
        var targetLanguage = LanguageCode.FromTrusted(langCode);

        var published = await repository.GetPublishedExercisesAsync(targetLanguage, cancellationToken: cancellationToken);
        var recentSessions = await repository.GetUserSessionsAsync(userId, targetLanguage, limit: 12, cancellationToken);

        var abandonedAny = false;
        foreach (var s in recentSessions)
        {
            var prevStatus = s.Status;
            s.MarkAbandonedIfExpired(nowUtc);
            if (s.Status != prevStatus)
            {
                abandonedAny = true;
            }
        }

        if (abandonedAny)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        var completedThisWeek = await repository.GetCompletedSessionsCountSinceAsync(
            userId,
            targetLanguage,
            nowUtc.AddDays(-7),
            cancellationToken);

        var weeklyGoal = ExerciseLimits.WeeklyPracticeGoalSessions;
        var weeklyPercent = Math.Min(100, (int)Math.Round((completedThisWeek * 100.0) / weeklyGoal, MidpointRounding.AwayFromZero));

        var activeSession = recentSessions.FirstOrDefault(s => s.Status == ExerciseSessionStatus.InProgress);
        var activeAnswered = activeSession?.Items.Count(i => i.IsAnswered) ?? 0;

        var modeList = new List<PracticeModeSummaryDto>
        {
            new(
                "mixed",
                null,
                published.Count,
                published.Select(e => e.LevelCode).Distinct().OrderBy(l => l).ToArray())
        };

        foreach (var type in Enum.GetValues<ExerciseType>())
        {
            var matching = published.Where(e => e.Type == type).ToArray();
            modeList.Add(new PracticeModeSummaryDto(
                type.ToString().ToLowerInvariant(),
                type,
                matching.Length,
                matching.Select(e => e.LevelCode).Distinct().OrderBy(l => l).ToArray()));
        }

        var recentDtos = recentSessions
            .Take(8)
            .Select(s => new RecentPracticeSessionDto(
                s.Id,
                s.Mode,
                s.Status,
                s.TotalItems,
                s.CorrectItems,
                s.ScorePercent,
                s.XpAwarded,
                s.Items.Count(i => i.IsAnswered && !i.IsCorrect),
                s.StartedAtUtc,
                s.CompletedAtUtc))
            .ToArray();

        return new PracticeOverviewDto(
            targetLanguage.Value,
            published.Count,
            completedThisWeek,
            weeklyGoal,
            weeklyPercent,
            activeSession?.Id,
            activeAnswered,
            activeSession?.TotalItems ?? 0,
            modeList,
            recentDtos);
    }

    public async Task<Outcome<GradeResultDto>> CheckSingleExerciseAsync(
        Guid exerciseId,
        CheckExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        var exercise = await repository.FindByIdWithDetailsAsync(exerciseId, cancellationToken);
        if (exercise is null || exercise.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Exercise not found.");
        }

        if (request.ExerciseVersion != exercise.Version)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.ExerciseVersionConflict,
                "Exercise version is outdated. Reload the latest version before submitting.");
        }

        return gradingService.Grade(
            exercise.Type,
            exercise.TargetLanguage.Value,
            exercise.AccentPolicy,
            exercise.Direction,
            exercise.AnswerKeyJson,
            exercise.Explanation,
            request.Answer,
            request.UsedHint);
    }

    public async Task<Outcome<ExerciseSessionDto>> StartSessionAsync(
        Guid userId,
        StartExerciseSessionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(preferences.ActiveTargetLanguage);
        var targetLanguage = LanguageCode.FromTrusted(langCode);
        var desiredCount = Math.Clamp(request.Count ?? ExerciseLimits.DefaultSessionSize, 1, ExerciseLimits.MaxSessionSize);

        var candidates = await repository.GetPublishedExercisesAsync(
            targetLanguage,
            request.LessonId,
            request.CourseSlug,
            request.ExerciseType,
            request.LevelCode,
            cancellationToken);

        // If filtered by lessonId and empty, fallback to course/language pool so student is never stuck
        if (candidates.Count == 0 && request.LessonId.HasValue)
        {
            candidates = await repository.GetPublishedExercisesAsync(
                targetLanguage,
                lessonId: null,
                courseSlug: request.CourseSlug,
                type: request.ExerciseType,
                levelCode: request.LevelCode,
                cancellationToken: cancellationToken);
        }

        if (candidates.Count == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.SessionNoExercisesAvailable,
                "No published exercises are available for the selected filter.");
        }

        var selected = SelectBalancedExercises(candidates, desiredCount);
        var mode = !string.IsNullOrWhiteSpace(request.Mode)
            ? request.Mode.Trim().ToLowerInvariant()
            : request.ExerciseType?.ToString().ToLowerInvariant() ?? "mixed";

        var session = ExerciseSession.Create(
            userId,
            targetLanguage,
            mode,
            nowUtc,
            request.LessonId,
            request.CourseSlug);

        for (var i = 0; i < selected.Count; i++)
        {
            var ex = selected[i];
            var snapshot = BuildPromptSnapshotJson(ex);
            session.AddItem(
                ex.Id,
                ex.Version,
                ex.Type,
                ex.AccentPolicy,
                snapshot,
                ex.AnswerKeyJson,
                position: i + 1);
        }

        await repository.AddSessionAsync(session, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSessionDto(session);
    }

    public async Task<Guid> CreatePrivateSessionFromSpecsAsync(
        Guid userId,
        string targetLanguageCode,
        string mode,
        IReadOnlyList<LangLab.Content.Contracts.PrivateExerciseItemSpec> items,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(targetLanguageCode);
        var targetLanguage = LanguageCode.FromTrusted(langCode);

        var session = ExerciseSession.Create(
            userId,
            targetLanguage,
            string.IsNullOrWhiteSpace(mode) ? "ai-personal" : mode,
            nowUtc,
            lessonId: null,
            courseSlug: null);

        for (var i = 0; i < items.Count; i++)
        {
            var spec = items[i];
            var type = Enum.TryParse<ExerciseType>(spec.ExerciseType, ignoreCase: true, out var parsedType)
                ? parsedType
                : ExerciseType.MultipleChoice;
            var difficulty = Enum.TryParse<ExerciseDifficulty>(spec.Difficulty, ignoreCase: true, out var parsedDiff)
                ? parsedDiff
                : ExerciseDifficulty.Medium;
            var accentPolicy = Enum.TryParse<AccentPolicy>(spec.AccentPolicy, ignoreCase: true, out var parsedAccent)
                ? parsedAccent
                : AccentPolicy.Lenient;
            TranslationDirection? direction = Enum.TryParse<TranslationDirection>(spec.Direction, ignoreCase: true, out var parsedDir)
                ? parsedDir
                : null;

            var payloadElement = ParseOrEmptyObject(spec.PayloadJson);
            var snapshot = new StoredPromptSnapshot(
                spec.ExerciseId,
                Version: 1,
                langCode,
                spec.InstructionLocale,
                spec.LevelCode,
                type,
                difficulty,
                accentPolicy,
                direction,
                spec.Topic,
                spec.Prompt,
                spec.Hint,
                spec.Explanation,
                payloadElement);

            var snapshotJson = JsonSerializer.Serialize(snapshot, JsonOptions);
            session.AddItem(
                spec.ExerciseId,
                exerciseVersion: 1,
                type,
                accentPolicy,
                snapshotJson,
                spec.AnswerKeyJson,
                position: i + 1);
        }

        await repository.AddSessionAsync(session, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return session.Id;
    }

    public async Task<ExerciseSessionDto> CreateCustomSessionFromExercisesAsync(
        Guid userId,
        LanguageCode targetLanguage,
        IReadOnlyList<Exercise> exercises,
        string mode,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var session = ExerciseSession.Create(
            userId,
            targetLanguage,
            mode,
            nowUtc,
            lessonId: null,
            courseSlug: null);

        for (var i = 0; i < exercises.Count; i++)
        {
            var ex = exercises[i];
            var snapshot = BuildPromptSnapshotJson(ex);
            session.AddItem(
                ex.Id,
                ex.Version,
                ex.Type,
                ex.AccentPolicy,
                snapshot,
                ex.AnswerKeyJson,
                position: i + 1);
        }

        await repository.AddSessionAsync(session, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSessionDto(session);
    }

    public async Task<Outcome<ExerciseSessionDto>> GetSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var prev = session.Status;
        session.MarkAbandonedIfExpired(_timeProvider.GetUtcNow());
        if (session.Status != prev)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        return MapSessionDto(session);
    }

    public async Task<Outcome<SubmitSessionAnswerResponse>> SubmitAnswerAsync(
        Guid userId,
        Guid sessionId,
        SubmitSessionAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RequestId) || request.RequestId.Trim().Length > ExerciseLimits.RequestIdMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("requestId", "A unique requestId is required.");
        }

        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        // Idempotent submission check by (SessionId, RequestId)
        var trimmedReqId = request.RequestId.Trim();
        var existingAttempt = await repository.FindAttemptByRequestIdAsync(sessionId, trimmedReqId, cancellationToken);
        if (existingAttempt is not null)
        {
            var prevGrade = JsonSerializer.Deserialize<GradeResultDto>(existingAttempt.FeedbackJson, JsonOptions)!;
            var orderedItems = session.Items.OrderBy(i => i.Position).ToArray();
            var answered = orderedItems.Count(i => i.IsAnswered);
            var nextIdx = FindNextUnansweredIndex(orderedItems);
            return new SubmitSessionAnswerResponse(
                session.Id,
                existingAttempt.SessionItemId,
                prevGrade,
                answered,
                session.TotalItems,
                nextIdx,
                answered >= session.TotalItems,
                DuplicateRequest: true);
        }

        if (session.Status != ExerciseSessionStatus.InProgress)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.SessionAlreadyCompleted,
                "This practice session is no longer active.");
        }

        var item = session.Items.SingleOrDefault(i => i.Id == request.SessionItemId);
        if (item is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Session item not found.");
        }

        var promptSnapshot = JsonSerializer.Deserialize<StoredPromptSnapshot>(item.PromptSnapshotJson, JsonOptions);
        var nowUtc = _timeProvider.GetUtcNow();
        var submittedJson = request.Answer.GetRawText();

        GradeResultDto grade;
        if (IsAiGradedType(item.ExerciseType))
        {
            if (aiExerciseGrader is null)
            {
                grade = new GradeResultDto(
                    IsCorrect: false,
                    Score: 0.0,
                    MaxScore: 1.0,
                    AccentWarning: false,
                    UsedHint: request.UsedHint,
                    CanonicalAnswer: string.Empty,
                    AcceptableAnswers: [],
                    Explanation: "AI grading service is not configured. Your draft has been saved.",
                    ItemFeedback: [],
                    GradeStatus: "ProviderUnavailable");
            }
            else
            {
                var aiRes = await aiExerciseGrader.GradeAsync(
                    new AiExerciseGradeRequest(
                        UserId: userId,
                        ExerciseType: item.ExerciseType.ToString(),
                        TargetLanguage: session.TargetLanguage.Value,
                        InstructionLocale: promptSnapshot?.InstructionLocale ?? DefaultLocales.Ukrainian,
                        LevelCode: promptSnapshot?.LevelCode ?? "A1",
                        Prompt: promptSnapshot?.Prompt ?? string.Empty,
                        PayloadJson: promptSnapshot?.Payload.GetRawText() ?? "{}",
                        AnswerKeyJson: item.AnswerKeySnapshotJson,
                        SubmittedAnswerJson: submittedJson,
                        UsedHint: request.UsedHint,
                        TraceId: trimmedReqId),
                    cancellationToken);

                var adjustedScore = request.UsedHint && aiRes.Score > 0 && aiRes.GradeStatus == "Graded"
                    ? Math.Round(aiRes.Score * ExerciseLimits.HintScoreMultiplier, 2, MidpointRounding.AwayFromZero)
                    : aiRes.Score;

                grade = new GradeResultDto(
                    IsCorrect: aiRes.IsCorrect,
                    Score: adjustedScore,
                    MaxScore: aiRes.MaxScore,
                    AccentWarning: false,
                    UsedHint: request.UsedHint,
                    CanonicalAnswer: aiRes.CanonicalAnswer,
                    AcceptableAnswers: string.IsNullOrWhiteSpace(aiRes.CanonicalAnswer) ? [] : [aiRes.CanonicalAnswer],
                    Explanation: aiRes.Explanation,
                    ItemFeedback: [],
                    GradeStatus: aiRes.GradeStatus,
                    RubricSummary: aiRes.RubricSummary,
                    Suggestions: aiRes.Suggestions,
                    RubricFeedback: aiRes.RubricFeedback
                        .Select(r => new GradeRubricCriterionDto(r.Name, r.Score, r.MaxScore, r.Comment))
                        .ToArray(),
                    Transcript: aiRes.Transcript);
            }

            if (string.Equals(grade.GradeStatus, "ProviderUnavailable", StringComparison.OrdinalIgnoreCase))
            {
                var unavailableFeedbackJson = JsonSerializer.Serialize(grade, JsonOptions);
                item.RecordProviderUnavailable(submittedJson, unavailableFeedbackJson);
                session.Touch(nowUtc);
                await repository.SaveChangesAsync(cancellationToken);

                var currentItems = session.Items.OrderBy(i => i.Position).ToArray();
                var answeredNow = currentItems.Count(i => i.IsAnswered);
                return new SubmitSessionAnswerResponse(
                    session.Id,
                    item.Id,
                    grade,
                    answeredNow,
                    session.TotalItems,
                    FindNextUnansweredIndex(currentItems),
                    answeredNow >= session.TotalItems,
                    DuplicateRequest: false);
            }
        }
        else
        {
            var gradeOutcome = gradingService.Grade(
                item.ExerciseType,
                session.TargetLanguage.Value,
                item.AccentPolicy,
                promptSnapshot?.Direction,
                item.AnswerKeySnapshotJson,
                promptSnapshot?.Explanation ?? string.Empty,
                request.Answer,
                request.UsedHint);

            if (gradeOutcome.Value is DomainFailure failure)
            {
                return failure;
            }

            grade = (GradeResultDto)gradeOutcome.Value;
        }

        var feedbackJson = JsonSerializer.Serialize(grade, JsonOptions);

        var attempt = ExerciseAttempt.Create(
            session.Id,
            item.Id,
            trimmedReqId,
            submittedJson,
            grade.Score,
            grade.IsCorrect,
            request.UsedHint,
            grade.AccentWarning,
            feedbackJson,
            nowUtc);

        item.RecordEvaluation(grade.IsCorrect, grade.Score, request.UsedHint, grade.AccentWarning, feedbackJson);
        session.Touch(nowUtc);

        await repository.AddAttemptAsync(attempt, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        // Automatically capture mistakes or track mastery progress (#123 [UX02])
        if (mistakeRepository is not null)
        {
            var existingMistake = await mistakeRepository.FindAsync(
                userId,
                session.TargetLanguage,
                MistakeSourceType.PracticeExercise,
                item.ExerciseId,
                cancellationToken);

            var promptPreview = promptSnapshot?.Prompt ?? string.Empty;
            var expectedPreview = grade.CanonicalAnswer ?? string.Empty;
            var submittedPreview = ExtractSubmittedPreview(request.Answer);

            if (!grade.IsCorrect)
            {
                if (existingMistake is null)
                {
                    await mistakeRepository.AddAsync(
                        UserMistake.Create(
                            userId,
                            session.TargetLanguage,
                            MistakeSourceType.PracticeExercise,
                            item.ExerciseId,
                            promptPreview,
                            expectedPreview,
                            submittedPreview,
                            nowUtc),
                        cancellationToken);
                }
                else
                {
                    existingMistake.RecordMistake(promptPreview, expectedPreview, submittedPreview, nowUtc);
                }

                await mistakeRepository.SaveChangesAsync(cancellationToken);
            }
            else if (existingMistake is { IsActive: true })
            {
                existingMistake.RecordCorrectReview(nowUtc);
                await mistakeRepository.SaveChangesAsync(cancellationToken);
            }
        }

        var itemsAfter = session.Items.OrderBy(i => i.Position).ToArray();
        var answeredCount = itemsAfter.Count(i => i.IsAnswered);
        var nextIndex = FindNextUnansweredIndex(itemsAfter);

        return new SubmitSessionAnswerResponse(
            session.Id,
            item.Id,
            grade,
            answeredCount,
            session.TotalItems,
            nextIndex,
            answeredCount >= session.TotalItems,
            DuplicateRequest: false);
    }

    public async Task<Outcome<SkipSessionItemResponse>> SkipItemAsync(
        Guid userId,
        Guid sessionId,
        SkipSessionItemRequest request,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        if (session.Status != ExerciseSessionStatus.InProgress)
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.SessionAlreadyCompleted, "This practice session is no longer active.");
        }

        var item = session.Items.SingleOrDefault(i => i.Id == request.SessionItemId);
        if (item is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Session item not found.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        item.MarkSkipped();
        session.Touch(nowUtc);
        await repository.SaveChangesAsync(cancellationToken);

        var ordered = session.Items.OrderBy(i => i.Position).ToArray();
        var answered = ordered.Count(i => i.IsAnswered);
        var nextIndex = FindNextUnansweredIndex(ordered);

        return new SkipSessionItemResponse(
            session.Id,
            item.Id,
            answered,
            session.TotalItems,
            nextIndex,
            answered >= session.TotalItems);
    }

    public async Task<Outcome<DictationTranscriptDto>> GetDictationAudioSourceAsync(
        Guid userId,
        Guid sessionId,
        Guid itemId,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var item = session.Items.SingleOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Session item not found.");
        }

        var audioText = ExtractDictationText(item.AnswerKeySnapshotJson);
        if (string.IsNullOrWhiteSpace(audioText))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.AudioAssetNotFound, "No audio text available for this exercise item.");
        }

        return new DictationTranscriptDto(item.Id, audioText, session.TargetLanguage.Value);
    }

    public async Task<Outcome<CompleteSessionResponse>> CompleteSessionAsync(
        Guid userId,
        Guid sessionId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var items = session.Items.ToArray();
        var total = items.Length;
        var correctCount = items.Count(i => i.IsAnswered && i.IsCorrect);
        var errorCount = items.Count(i => !i.IsAnswered || !i.IsCorrect);
        var totalScoreSum = items.Sum(i => i.IsAnswered ? i.Score : 0.0);
        var scorePercent = total == 0
            ? 0
            : Math.Clamp((int)Math.Round((totalScoreSum * 100.0) / total, MidpointRounding.AwayFromZero), 0, 100);

        var durationSeconds = (int)Math.Clamp((nowUtc - session.StartedAtUtc).TotalSeconds, 0, ContentLimits.MaxActiveIntervalSeconds);

        var (xpAwarded, dailyGoalBonus, totalXp, currentStreak) =
            await progressHandler.RecordPracticeCompletionAsync(
                userId,
                session.Id,
                session.LessonId,
                session.TargetLanguage.Value,
                durationSeconds,
                preferences,
                cancellationToken);

        if (session.Status != ExerciseSessionStatus.Completed)
        {
            session.Complete(correctCount, scorePercent, xpAwarded, nowUtc);
            await repository.SaveChangesAsync(cancellationToken);
        }

        return new CompleteSessionResponse(
            session.Id,
            session.Status,
            total,
            session.CorrectItems,
            session.ScorePercent,
            errorCount,
            session.XpAwarded,
            dailyGoalBonus,
            totalXp,
            currentStreak,
            durationSeconds,
            session.CompletedAtUtc ?? nowUtc);
    }

    public async Task<Outcome<ExerciseSessionDto>> RetryErrorsAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var source = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (source is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (source.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var missedItems = source.Items
            .OrderBy(i => i.Position)
            .Where(i => !i.IsAnswered || !i.IsCorrect || i.Score < 1.0)
            .ToArray();

        if (missedItems.Length == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "sessionId",
                "This session has no errors to retry.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var retrySession = ExerciseSession.Create(
            userId,
            source.TargetLanguage,
            "retry-errors",
            nowUtc,
            source.LessonId,
            source.CourseSlug,
            sourceSessionId: source.Id);

        for (var i = 0; i < missedItems.Length; i++)
        {
            var srcItem = missedItems[i];
            retrySession.AddItem(
                srcItem.ExerciseId,
                srcItem.ExerciseVersion,
                srcItem.ExerciseType,
                srcItem.AccentPolicy,
                srcItem.PromptSnapshotJson,
                srcItem.AnswerKeySnapshotJson,
                position: i + 1);
        }

        await repository.AddSessionAsync(retrySession, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSessionDto(retrySession);
    }

    private static IReadOnlyList<Exercise> SelectBalancedExercises(IReadOnlyList<Exercise> candidates, int count)
    {
        if (candidates.Count <= count)
        {
            return candidates;
        }

        // Round-robin across exercise types so mixed sessions feel varied & engaging
        var buckets = candidates
            .GroupBy(e => e.Type)
            .Select(g => new Queue<Exercise>(g.OrderBy(e => e.LevelCode).ThenBy(e => e.Id)))
            .ToList();

        var selected = new List<Exercise>(count);
        while (selected.Count < count && buckets.Count > 0)
        {
            for (var i = buckets.Count - 1; i >= 0 && selected.Count < count; i--)
            {
                if (buckets[i].Count > 0)
                {
                    selected.Add(buckets[i].Dequeue());
                }

                if (buckets[i].Count == 0)
                {
                    buckets.RemoveAt(i);
                }
            }
        }

        return selected;
    }

    private static string BuildPromptSnapshotJson(Exercise ex)
    {
        var payloadElement = ParseOrEmptyObject(ex.PayloadJson);
        var snapshot = new StoredPromptSnapshot(
            ex.Id,
            ex.Version,
            ex.TargetLanguage.Value,
            ex.InstructionLocale,
            ex.LevelCode,
            ex.Type,
            ex.Difficulty,
            ex.AccentPolicy,
            ex.Direction,
            ex.Topic,
            ex.Prompt,
            ex.Hint,
            ex.Explanation,
            payloadElement);
        return JsonSerializer.Serialize(snapshot, JsonOptions);
    }

    private static ExerciseSessionDto MapSessionDto(ExerciseSession session)
    {
        var ordered = session.Items.OrderBy(i => i.Position).ToArray();
        var itemDtos = ordered.Select(item =>
        {
            var snap = JsonSerializer.Deserialize<StoredPromptSnapshot>(item.PromptSnapshotJson, JsonOptions)!;
            var safePayload = snap.Type == ExerciseType.Dictation
                ? SanitizeDictationPayload(snap.Payload)
                : snap.Payload;

            var publicPrompt = new PublicExercisePromptDto(
                snap.ExerciseId,
                snap.Version,
                snap.TargetLanguage,
                snap.InstructionLocale,
                snap.LevelCode,
                snap.Type,
                snap.Difficulty,
                snap.AccentPolicy,
                snap.Direction,
                snap.Topic,
                snap.Prompt,
                !string.IsNullOrWhiteSpace(snap.Hint),
                snap.Hint,
                safePayload);

            var feedback = string.IsNullOrWhiteSpace(item.LastFeedbackJson)
                ? null
                : JsonSerializer.Deserialize<GradeResultDto>(item.LastFeedbackJson, JsonOptions);

            var isDictation = item.ExerciseType == ExerciseType.Dictation;
            return new ExerciseSessionItemDto(
                item.Id,
                item.ExerciseId,
                item.ExerciseVersion,
                item.Position,
                publicPrompt,
                item.IsAnswered,
                item.IsCorrect,
                item.Score,
                item.UsedHint,
                item.AccentWarning,
                feedback,
                item.IsSkipped,
                item.GradeStatus,
                item.DraftAnswerJson,
                AudioUrl: isDictation ? $"/api/exercise-sessions/{session.Id}/items/{item.Id}/audio" : null,
                HasTranscript: isDictation);
        }).ToArray();

        var answered = itemDtos.Count(i => i.IsAnswered);
        var correct = itemDtos.Count(i => i.IsAnswered && i.IsCorrect);
        var errors = itemDtos.Count(i => i.IsAnswered && !i.IsCorrect);
        var currentIndex = FindNextUnansweredIndex(ordered);

        return new ExerciseSessionDto(
            session.Id,
            session.TargetLanguage.Value,
            session.LessonId,
            session.CourseSlug,
            session.Mode,
            session.Status,
            session.SourceSessionId,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            session.TotalItems,
            answered,
            session.Status == ExerciseSessionStatus.Completed ? session.CorrectItems : correct,
            currentIndex,
            session.ScorePercent,
            session.XpAwarded,
            errors,
            itemDtos);
    }

    private static int FindNextUnansweredIndex(IReadOnlyList<ExerciseSessionItem> orderedItems)
    {
        for (var i = 0; i < orderedItems.Count; i++)
        {
            if (!orderedItems[i].IsAnswered)
            {
                return i;
            }
        }

        return Math.Max(0, orderedItems.Count - 1);
    }

    private static JsonElement ParseOrEmptyObject(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var empty = JsonDocument.Parse("{}");
            return empty.RootElement.Clone();
        }
    }

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    private static bool IsAiGradedType(ExerciseType type) =>
        type is ExerciseType.FreeWriting or ExerciseType.RoleplayPrompt or ExerciseType.SpokenResponse;

    private static string? ExtractDictationText(string answerKeyJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("audioText", out var at) && at.ValueKind == JsonValueKind.String)
            {
                var val = at.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }

            if (root.TryGetProperty("acceptedAnswers", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in arr.EnumerateArray())
                {
                    if (el.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(el.GetString()))
                    {
                        return el.GetString()!.Trim();
                    }
                }
            }
        }
        catch (JsonException) { }

        return null;
    }

    private static JsonElement SanitizeDictationPayload(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return payload;
        }

        var filtered = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in payload.EnumerateObject())
        {
            if (prop.Name.Equals("audioText", StringComparison.OrdinalIgnoreCase) ||
                prop.Name.Equals("transcript", StringComparison.OrdinalIgnoreCase) ||
                prop.Name.Equals("answer", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            filtered[prop.Name] = prop.Value.Clone();
        }

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(filtered, JsonOptions));
        return doc.RootElement.Clone();
    }

    private static string? ExtractSubmittedPreview(JsonElement answer) =>
        answer.ValueKind switch
        {
            JsonValueKind.String => answer.GetString(),
            JsonValueKind.Object when answer.TryGetProperty("text", out var t) => t.GetString(),
            JsonValueKind.Object when answer.TryGetProperty("optionText", out var ot) => ot.GetString(),
            JsonValueKind.Object when answer.TryGetProperty("selectedOptionId", out var oid) => oid.GetString(),
            _ => answer.GetRawText()
        };

    private sealed record StoredPromptSnapshot(
        Guid ExerciseId,
        int Version,
        string TargetLanguage,
        string InstructionLocale,
        string LevelCode,
        ExerciseType Type,
        ExerciseDifficulty Difficulty,
        AccentPolicy AccentPolicy,
        TranslationDirection? Direction,
        string Topic,
        string Prompt,
        string? Hint,
        string Explanation,
        JsonElement Payload);
}
