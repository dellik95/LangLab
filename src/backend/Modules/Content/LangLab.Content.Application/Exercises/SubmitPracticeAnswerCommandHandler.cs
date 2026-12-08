using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Mistakes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Exercises;

public sealed class SubmitPracticeAnswerCommandHandler(
    IExerciseRepository repository,
    ExerciseGradingService gradingService,
    TimeProvider? timeProvider = null,
    IMistakeRepository? mistakeRepository = null,
    IAiExerciseGrader? aiExerciseGrader = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<SubmitSessionAnswerResponse>> HandleAsync(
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

    private static bool IsAiGradedType(ExerciseType type) =>
        type is ExerciseType.FreeWriting or ExerciseType.RoleplayPrompt or ExerciseType.SpokenResponse;

    private static string? ExtractSubmittedPreview(JsonElement answer) =>
        answer.ValueKind switch
        {
            JsonValueKind.String => answer.GetString(),
            JsonValueKind.Object when answer.TryGetProperty("text", out var t) => t.GetString(),
            JsonValueKind.Object when answer.TryGetProperty("optionText", out var ot) => ot.GetString(),
            JsonValueKind.Object when answer.TryGetProperty("selectedOptionId", out var oid) => oid.GetString(),
            _ => answer.GetRawText()
        };
}
