using System.Text.Json;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Exercises;

/// <summary>
/// Implements IAiExerciseGrader (#121 [L06b]) by delegating open-ended practice exercises
/// (FreeWriting, RoleplayPrompt, SpokenResponse) to the AI Writing Coach and Speaking Coach
/// pipelines while preserving entitlement/quota enforcement, safety guardrails, and graceful fallback.
/// </summary>
public sealed class AiExerciseGrader(
    CreateWritingReviewCommandHandler writingReviewHandler,
    CreateSpeakingAttemptCommandHandler speakingHandler,
    IFeatureAccessPipeline? featureAccess = null) : IAiExerciseGrader
{
    private const string FreeWritingType = "FreeWriting";
    private const string RoleplayPromptType = "RoleplayPrompt";
    private const string SpokenResponseType = "SpokenResponse";
    private const string GradeStatusGraded = "Graded";
    private const string GradeStatusProviderUnavailable = "ProviderUnavailable";
    private const string WritingTypeEssay = "essay";
    private const string WritingTypeMessage = "message";
    private const string DefaultAudioContentType = "audio/webm";
    private const int MinWritingCharacters = 10;
    private const int MaxSuggestionsCount = 5;
    private const int ScorePrecisionDigits = 2;
    private const double ScorePercentDivisor = 100.0;
    private const double PassScoreThreshold = 0.6;
    private const double MaxCriterionScore = 1.0;

    public async Task<AiExerciseGradeResult> GradeAsync(
        AiExerciseGradeRequest request,
        CancellationToken cancellationToken = default)
    {
        return request.ExerciseType switch
        {
            FreeWritingType => await GradeFreeWritingAsync(request, WritingTypeEssay, cancellationToken),
            RoleplayPromptType => await GradeFreeWritingAsync(request, WritingTypeMessage, cancellationToken),
            SpokenResponseType => await GradeSpokenResponseAsync(request, cancellationToken),
            _ => new AiExerciseGradeResult(
                IsCorrect: false,
                Score: 0,
                MaxScore: MaxCriterionScore,
                GradeStatus: GradeStatusProviderUnavailable,
                CanonicalAnswer: string.Empty,
                Explanation: $"Unsupported AI exercise type '{request.ExerciseType}'.",
                RubricSummary: null,
                Suggestions: [],
                RubricFeedback: [],
                Transcript: null)
        };
    }

    private async Task<AiExerciseGradeResult> GradeFreeWritingAsync(
        AiExerciseGradeRequest request,
        string writingType,
        CancellationToken cancellationToken)
    {
        var submittedText = ExtractString(request.SubmittedAnswerJson, "text", "response", "message");
        var isEn = string.Equals(request.InstructionLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase);

        if (featureAccess is not null)
        {
            var decision = await featureAccess.EvaluateAsync(
                new FeatureAccessContext(
                    request.UserId,
                    RequiredFeature: EntitlementKeys.AiWritingReview,
                    QuotaResource: QuotaResourceKeys.AiTokens,
                    QuotaScope: AiAgentKeys.WritingCoach),
                cancellationToken);
            if (!decision.IsAllowed && decision.Denial is not null)
            {
                return BuildProviderUnavailableResult(decision.Denial.Message, isEn, request.AnswerKeyJson);
            }
        }

        if (string.IsNullOrWhiteSpace(submittedText) || submittedText.Trim().Length < MinWritingCharacters)
        {
            return new AiExerciseGradeResult(
                IsCorrect: false,
                Score: 0.0,
                MaxScore: MaxCriterionScore,
                GradeStatus: GradeStatusGraded,
                CanonicalAnswer: ExtractSampleAnswer(request.AnswerKeyJson),
                Explanation: isEn
                    ? "Please write at least a full sentence (10+ characters) so AI can evaluate your response."
                    : "Будь ласка, напишіть хоча б одне повне речення (від 10 символів), щоб AI міг оцінити відповідь.",
                RubricSummary: null,
                Suggestions: [],
                RubricFeedback: [],
                Transcript: null);
        }

        try
        {
            var outcome = await writingReviewHandler.HandleAsync(
                request.UserId,
                new CreateWritingReviewRequest(
                    SourceText: submittedText.Trim(),
                    TargetLanguage: request.TargetLanguage,
                    InstructionLocale: request.InstructionLocale,
                    LevelCode: request.LevelCode,
                    WritingType: writingType,
                    SourceVersion: 1,
                    RequestId: $"practice:{request.TraceId}"),
                request.TraceId,
                cancellationToken);

            if (outcome.Value is DomainFailure failure)
            {
                return BuildProviderUnavailableResult(failure.GetMessage(), isEn, request.AnswerKeyJson);
            }

            var review = (WritingReviewDto)outcome.Value;
            var normalizedScore = Math.Round(Math.Clamp(review.OverallScore, 0, 100) / ScorePercentDivisor, ScorePrecisionDigits);
            var isCorrect = normalizedScore >= PassScoreThreshold;

            var rubric = new List<AiRubricCriterionDto>
            {
                new(isEn ? "Grammar" : "Граматика", Math.Round(review.GrammarScore / ScorePercentDivisor, ScorePrecisionDigits), MaxCriterionScore, string.Empty),
                new(isEn ? "Vocabulary" : "Словниковий запас", Math.Round(review.VocabularyScore / ScorePercentDivisor, ScorePrecisionDigits), MaxCriterionScore, string.Empty),
                new(isEn ? "Coherence" : "Зв'язність", Math.Round(review.CoherenceScore / ScorePercentDivisor, ScorePrecisionDigits), MaxCriterionScore, string.Empty),
                new(isEn ? "Style & Pragmatics" : "Стиль та доречність", Math.Round(review.StyleScore / ScorePercentDivisor, ScorePrecisionDigits), MaxCriterionScore, string.Empty)
            };

            var suggestions = review.Annotations
                .Take(MaxSuggestionsCount)
                .Select(a => string.IsNullOrWhiteSpace(a.OriginalText)
                    ? $"{a.Replacement} — {a.Explanation}"
                    : $"{a.OriginalText} → {a.Replacement}: {a.Explanation}")
                .ToArray();

            return new AiExerciseGradeResult(
                IsCorrect: isCorrect,
                Score: normalizedScore,
                MaxScore: MaxCriterionScore,
                GradeStatus: GradeStatusGraded,
                CanonicalAnswer: string.IsNullOrWhiteSpace(review.CorrectedText) ? ExtractSampleAnswer(request.AnswerKeyJson) : review.CorrectedText,
                Explanation: review.SummaryFeedback,
                RubricSummary: review.SummaryFeedback,
                Suggestions: suggestions,
                RubricFeedback: rubric,
                Transcript: null);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return BuildProviderUnavailableResult("AI grading service is temporarily unavailable.", isEn, request.AnswerKeyJson);
        }
    }

    private static string NormalizeText(string text) =>
        string.Join(' ', new string(text.Normalize().Select(c => char.IsPunctuation(c) ? ' ' : c).ToArray())
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private async Task<AiExerciseGradeResult> GradeSpokenResponseAsync(
        AiExerciseGradeRequest request,
        CancellationToken cancellationToken)
    {
        var isEn = string.Equals(request.InstructionLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase);

        if (featureAccess is not null)
        {
            var decision = await featureAccess.EvaluateAsync(
                new FeatureAccessContext(
                    request.UserId,
                    RequiredFeature: EntitlementKeys.AiPronunciation,
                    QuotaResource: QuotaResourceKeys.AiTokens,
                    QuotaScope: AiAgentKeys.SpeakingCoach),
                cancellationToken);
            if (!decision.IsAllowed && decision.Denial is not null)
            {
                return BuildProviderUnavailableResult(decision.Denial.Message, isEn, request.AnswerKeyJson);
            }
        }

        var expectedText = ExtractExpectedPhrase(request.AnswerKeyJson, request.PayloadJson, request.Prompt);
        var audioBase64 = ExtractString(request.SubmittedAnswerJson, "audioBase64");
        var audioContentType = ExtractString(request.SubmittedAnswerJson, "audioContentType") ?? DefaultAudioContentType;
        var spokenHint = ExtractString(request.SubmittedAnswerJson, "transcript", "text", "spokenTranscriptHint");
        var consentGranted = ExtractBool(request.SubmittedAnswerJson, "consentGranted");

        if (string.IsNullOrWhiteSpace(audioBase64) && string.IsNullOrWhiteSpace(spokenHint))
        {
            return new AiExerciseGradeResult(
                IsCorrect: false,
                Score: 0.0,
                MaxScore: MaxCriterionScore,
                GradeStatus: GradeStatusGraded,
                CanonicalAnswer: expectedText,
                Explanation: isEn
                    ? "Please record your voice or enter your spoken response using the text fallback."
                    : "Будь ласка, запишіть голос або введіть відповідь через текстовий режим.",
                RubricSummary: null,
                Suggestions: [],
                RubricFeedback: [],
                Transcript: null);
        }

        try
        {
            var outcome = await speakingHandler.HandleAsync(
                request.UserId,
                new CreateSpeechAttemptRequest(
                    ExpectedText: expectedText,
                    TargetLanguage: request.TargetLanguage,
                    InstructionLocale: request.InstructionLocale,
                    LevelCode: request.LevelCode,
                    AudioBase64: audioBase64,
                    AudioContentType: audioContentType,
                    SpokenTranscriptHint: spokenHint,
                    ConsentGranted: consentGranted),
                request.TraceId,
                cancellationToken);

            if (outcome.Value is DomainFailure failure)
            {
                return BuildProviderUnavailableResult(failure.GetMessage(), isEn, request.AnswerKeyJson);
            }

            var attempt = (SpeechAttemptDto)outcome.Value;
            var rubric = new List<AiRubricCriterionDto>();
            double normalizedScore;
            if (attempt.OverallScore is int overall && attempt.AccuracyScore is int accuracy)
            {
                normalizedScore = overall / ScorePercentDivisor;
                rubric.Add(new(isEn ? "Phonetic similarity" : "Фонетична подібність", accuracy / ScorePercentDivisor, MaxCriterionScore, string.Empty));
                if (attempt.FluencyScore is int fluency)
                    rubric.Add(new(isEn ? "Continuity" : "Безперервність мовлення", fluency / ScorePercentDivisor, MaxCriterionScore, string.Empty));
            }
            else
            {
                normalizedScore = string.Equals(NormalizeText(attempt.Transcript), NormalizeText(expectedText),
                    StringComparison.OrdinalIgnoreCase) ? MaxCriterionScore : 0;
                rubric.Add(new(isEn ? "Text match" : "Збіг тексту", normalizedScore, MaxCriterionScore, string.Empty));
            }
            var isCorrect = normalizedScore >= PassScoreThreshold;

            var suggestions = attempt.FeedbackItems
                .Take(MaxSuggestionsCount)
                .Select(f => $"{f.Segment}: {(string.IsNullOrWhiteSpace(f.Suggestion) ? f.Comment : f.Suggestion)}")
                .ToArray();

            return new AiExerciseGradeResult(
                IsCorrect: isCorrect,
                Score: normalizedScore,
                MaxScore: MaxCriterionScore,
                GradeStatus: GradeStatusGraded,
                CanonicalAnswer: expectedText,
                Explanation: attempt.SummaryFeedback,
                RubricSummary: attempt.SummaryFeedback,
                Suggestions: suggestions,
                RubricFeedback: rubric,
                Transcript: attempt.Transcript);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return BuildProviderUnavailableResult("AI speech grading service is temporarily unavailable.", isEn, request.AnswerKeyJson);
        }
    }

    private static AiExerciseGradeResult BuildProviderUnavailableResult(string message, bool isEn, string answerKeyJson) =>
        new(
            IsCorrect: false,
            Score: 0.0,
            MaxScore: MaxCriterionScore,
            GradeStatus: GradeStatusProviderUnavailable,
            CanonicalAnswer: ExtractSampleAnswer(answerKeyJson),
            Explanation: isEn
                ? $"AI evaluation is temporarily unavailable ({message}). Your draft has been saved — you can retry or skip this item."
                : $"AI-перевірка тимчасово недоступна ({message}). Вашу чернетку збережено — ви можете спробувати ще раз або пропустити завдання.",
            RubricSummary: null,
            Suggestions: [],
            RubricFeedback: [],
            Transcript: null);

    private static string? ExtractString(string json, params string[] propertyNames)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.String)
            {
                return root.GetString();
            }

            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in propertyNames)
                {
                    if (root.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
                    {
                        var val = prop.GetString();
                        if (!string.IsNullOrWhiteSpace(val)) return val;
                    }
                }
            }
        }
        catch (JsonException) { }

        return null;
    }

    private static bool ExtractBool(string json, string propertyName)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty(propertyName, out var prop) &&
                prop.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return prop.GetBoolean();
            }
        }
        catch (JsonException) { }

        return false;
    }

    private static string ExtractSampleAnswer(string answerKeyJson) =>
        ExtractString(answerKeyJson, "sampleAnswer", "expectedText", "modelAnswer") ?? string.Empty;

    private static string ExtractExpectedPhrase(string answerKeyJson, string payloadJson, string prompt) =>
        ExtractString(answerKeyJson, "expectedText", "sampleAnswer")
        ?? ExtractString(payloadJson, "targetPhrase", "expectedText")
        ?? prompt;
}
