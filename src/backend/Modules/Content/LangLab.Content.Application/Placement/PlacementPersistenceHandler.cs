using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Placement;

public sealed record AdaptivePlacementQuestionDto(
    string Id,
    string LevelBand,
    string Skill,
    string Prompt,
    string? Context,
    IReadOnlyList<string> Options);

public sealed record AdaptivePlacementBandScoreDto(
    string LevelCode,
    int Correct,
    int Total);

public sealed record StartPlacementAttemptRequest(
    string? TargetLanguage = null,
    string? InstructionLocale = null,
    bool ForceRestart = false);

public sealed record SubmitPlacementAnswerRequest(
    string QuestionId,
    int SelectedOptionIndex);

public sealed record FinishPlacementAttemptRequest(
    string? SelfNote = null);

public sealed record PlacementAttemptDto(
    Guid AttemptId,
    string TargetLanguage,
    string InstructionLocale,
    PlacementAttemptStatus Status,
    string CurrentBand,
    int AnsweredCount,
    int TotalPlannedQuestions,
    AdaptivePlacementQuestionDto? NextQuestion,
    bool ReadyToFinish,
    string? RecommendedLevel,
    int ScorePercent,
    int CorrectCount,
    string? Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> FocusAreas,
    IReadOnlyList<AdaptivePlacementBandScoreDto> Breakdown,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);

public interface IPlacementRepository
{
    Task<PlacementAttempt?> FindByIdWithAnswersAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PlacementAttempt?> FindLatestActiveAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task<PlacementAttempt?> FindLatestAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default);
    Task AddAsync(PlacementAttempt attempt, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class PlacementPersistenceHandler(
    IPlacementRepository repository,
    TimeProvider? timeProvider = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] OrderedBands = ["A1", "A2", "B1", "B2", "C1"];
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    private sealed record QuestionDef(
        string Id,
        string LevelBand,
        string Skill,
        string PromptUk,
        string PromptEn,
        string? Context,
        IReadOnlyList<string> Options,
        int CorrectIndex);

    private static readonly IReadOnlyList<QuestionDef> SpanishAdaptiveBank =
    [
        new("es-a1-1", "A1", "grammar", "Оберіть правильну форму дієслова ser:", "Choose the correct form of ser:", "Yo ___ estudiante de español.", ["soy", "estoy", "eres", "son"], 0),
        new("es-a1-2", "A1", "vocabulary", "Як сказати «Доброго ранку» іспанською?", "How do you say 'Good morning' in Spanish?", null, ["Buenas noches", "Buenos días", "Hasta luego", "Por favor"], 1),
        new("es-a1-3", "A1", "grammar", "Оберіть правильний артикль:", "Choose the correct article:", "___ agua está fría.", ["El", "La", "Los", "Unas"], 0),
        new("es-a2-1", "A2", "grammar", "Оберіть правильну форму в минулому часі (Pretérito Indefinido):", "Choose the correct simple past form:", "Ayer nosotros ___ a Madrid.", ["vamos", "fuimos", "íbamos", "iremos"], 1),
        new("es-a2-2", "A2", "grammar", "Доповніть речення з дієсловом gustar:", "Complete the sentence with gustar:", "A mí me ___ mucho los viajes.", ["gusta", "gustan", "gusto", "gustas"], 1),
        new("es-a2-3", "A2", "vocabulary", "Оберіть правильний прийменник:", "Choose the correct preposition:", "Este regalo es ___ mi madre.", ["por", "para", "en", "sobre"], 1),
        new("es-b1-1", "B1", "grammar", "Оберіть правильний спосіб дієслова (Subjuntivo):", "Choose the correct verb mood (Subjunctive):", "Espero que tú ___ un buen viaje.", ["tienes", "tengas", "tendrás", "tuviste"], 1),
        new("es-b1-2", "B1", "grammar", "Оберіть правильну пару займенників:", "Choose the correct pronoun pair:", "¿Le diste el libro a Ana? — Sí, ___ di ayer.", ["le lo", "se lo", "me la", "nos lo"], 1),
        new("es-b1-3", "B1", "reading", "Що означає вираз «estar en las nubes»?", "What does 'estar en las nubes' mean?", "Durante la reunión, Carlos estaba en las nubes.", ["Бути дуже зайнятим", "Витати в хмарах / бути неуважним", "Летіти літаком", "Злитися на колег"], 1),
        new("es-b2-1", "B2", "grammar", "Оберіть правильну форму умовного речення:", "Choose the correct conditional clause:", "Si hubiera tenido tiempo, ___ al concierto.", ["habría ido", "iré", "fui", "vaya"], 0),
        new("es-b2-2", "B2", "grammar", "Оберіть правильний сполучник:", "Choose the correct connector:", "Salimos a caminar ___ llovía bastante.", ["aunque", "por lo tanto", "para que", "sin embargo"], 0),
        new("es-c1-1", "C1", "grammar", "Оберіть природний академічний зворот із Subjuntivo:", "Choose the natural academic subjunctive structure:", "Por mucho que ___ , no lograron convencer al comité.", ["insistieran", "insisten", "insistirán", "insistieron"], 0),
        new("es-c1-2", "C1", "vocabulary", "Оберіть точний синонім до «imprescindible»:", "Choose the exact synonym for 'imprescindible':", "Su participación resulta imprescindible para el proyecto.", ["opcional", "esencial", "pasajera", "discutible"], 1)
    ];

    public async Task<PlacementAttemptDto> StartOrResumeAsync(
        Guid userId,
        StartPlacementAttemptRequest request,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(request.TargetLanguage));
        var locale = NormalizeLocale(request.InstructionLocale);
        var nowUtc = _timeProvider.GetUtcNow();

        var existing = await repository.FindLatestActiveAsync(userId, lang, cancellationToken);
        if (existing is not null)
        {
            if (request.ForceRestart)
            {
                existing.Abandon();
            }
            else
            {
                return MapDto(existing);
            }
        }

        var attempt = PlacementAttempt.Create(userId, lang, locale, totalPlannedQuestions: 8, nowUtc);
        await repository.AddAsync(attempt, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapDto(attempt);
    }

    public async Task<Outcome<PlacementAttemptDto>> SubmitAnswerAsync(
        Guid userId,
        Guid attemptId,
        SubmitPlacementAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        var attempt = await repository.FindByIdWithAnswersAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.PlacementAttemptNotFound, "Placement attempt not found.");
        }

        if (attempt.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.PlacementAttemptForbidden, "You do not have access to this placement attempt.");
        }

        if (attempt.Status != PlacementAttemptStatus.InProgress)
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.PlacementAlreadyCompleted, "Placement attempt is already completed.");
        }

        var question = SpanishAdaptiveBank.FirstOrDefault(q =>
            string.Equals(q.Id, request.QuestionId?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (question is null)
        {
            return (DomainFailure)ValidationFailure.ForField("questionId", "Unknown placement question ID.");
        }

        if (attempt.Answers.Any(a => string.Equals(a.QuestionId, question.Id, StringComparison.OrdinalIgnoreCase)))
        {
            return MapDto(attempt);
        }

        var isCorrect = request.SelectedOptionIndex == question.CorrectIndex;
        var nextBand = ComputeNextAdaptiveBand(attempt.CurrentBand, isCorrect);

        attempt.RecordAnswer(
            question.Id,
            question.LevelBand,
            question.Skill,
            request.SelectedOptionIndex,
            isCorrect,
            nextBand,
            _timeProvider.GetUtcNow());

        await repository.SaveChangesAsync(cancellationToken);
        return MapDto(attempt);
    }

    public async Task<Outcome<PlacementAttemptDto>> FinishAsync(
        Guid userId,
        Guid attemptId,
        FinishPlacementAttemptRequest? request,
        CancellationToken cancellationToken = default)
    {
        var attempt = await repository.FindByIdWithAnswersAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.PlacementAttemptNotFound, "Placement attempt not found.");
        }

        if (attempt.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.PlacementAttemptForbidden, "You do not have access to this placement attempt.");
        }

        if (attempt.Status == PlacementAttemptStatus.Completed)
        {
            return MapDto(attempt);
        }

        var answers = attempt.Answers.ToArray();
        var total = Math.Max(1, answers.Length);
        var correct = answers.Count(a => a.IsCorrect);
        var scorePercent = (int)Math.Round(correct * 100.0 / total);

        var breakdown = OrderedBands
            .Select(band =>
            {
                var inBand = answers.Where(a => a.LevelBand == band).ToArray();
                return new AdaptivePlacementBandScoreDto(band, inBand.Count(a => a.IsCorrect), inBand.Length);
            })
            .Where(b => b.Total > 0)
            .ToArray();

        var recommendedLevel = DetermineRecommendedLevel(breakdown, correct, total, !string.IsNullOrWhiteSpace(request?.SelfNote));
        var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);

        var summary = isEn
            ? $"You answered {correct} of {answers.Length} adaptive questions correctly ({scorePercent}%). Recommended starting level: {recommendedLevel}."
            : $"Ви дали {correct} правильних відповідей із {answers.Length} адаптивних запитань ({scorePercent}%). Рекомендований стартовий рівень: {recommendedLevel}.";

        var strengths = breakdown
            .Where(b => b.Total > 0 && b.Correct == b.Total)
            .Select(b => isEn
                ? $"Strong mastery at CEFR {b.LevelCode} ({b.Correct}/{b.Total})."
                : $"Впевнене володіння матеріалом рівня {b.LevelCode} ({b.Correct}/{b.Total}).")
            .ToArray();
        if (strengths.Length == 0)
        {
            strengths =
            [
                isEn
                    ? "Clear baseline identified — structured lessons will accelerate your fluency."
                    : "Базовий рівень визначено — системні уроки допоможуть швидко вийти на новий етап."
            ];
        }

        var focusAreas = breakdown
            .Where(b => b.Total > 0 && b.Correct < b.Total)
            .Select(b => isEn
                ? $"Reinforce grammar and vocabulary structures at {b.LevelCode}."
                : $"Зміцніть граматику та лексику рівня {b.LevelCode}.")
            .Take(3)
            .ToArray();
        if (focusAreas.Length == 0)
        {
            focusAreas =
            [
                isEn
                    ? "Practice natural idioms and spontaneous conversation."
                    : "Практикуйте живі ідіоми та спонтанне мовлення."
            ];
        }

        attempt.Complete(
            recommendedLevel,
            scorePercent,
            correct,
            summary,
            JsonSerializer.Serialize(strengths, JsonOptions),
            JsonSerializer.Serialize(focusAreas, JsonOptions),
            JsonSerializer.Serialize(breakdown, JsonOptions),
            _timeProvider.GetUtcNow());

        await repository.SaveChangesAsync(cancellationToken);
        return MapDto(attempt);
    }

    public async Task<PlacementAttemptDto?> GetLatestAsync(
        Guid userId,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var attempt = await repository.FindLatestAsync(userId, lang, cancellationToken);
        return attempt is null ? null : MapDto(attempt);
    }

    private PlacementAttemptDto MapDto(PlacementAttempt attempt)
    {
        var answeredIds = attempt.Answers
            .Select(a => a.QuestionId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var readyToFinish = attempt.Status == PlacementAttemptStatus.InProgress &&
                            (answeredIds.Count >= attempt.TotalPlannedQuestions || answeredIds.Count >= SpanishAdaptiveBank.Count);

        AdaptivePlacementQuestionDto? nextQuestion = null;
        if (attempt.Status == PlacementAttemptStatus.InProgress && !readyToFinish)
        {
            var nextDef = SelectNextQuestion(attempt.CurrentBand, answeredIds);
            if (nextDef is not null)
            {
                var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);
                nextQuestion = new AdaptivePlacementQuestionDto(
                    nextDef.Id,
                    nextDef.LevelBand,
                    nextDef.Skill,
                    isEn ? nextDef.PromptEn : nextDef.PromptUk,
                    nextDef.Context,
                    nextDef.Options);
            }
            else
            {
                readyToFinish = true;
            }
        }

        var strengths = DeserializeOrEmpty<string>(attempt.StrengthsJson);
        var focusAreas = DeserializeOrEmpty<string>(attempt.FocusAreasJson);
        var breakdown = DeserializeOrEmpty<AdaptivePlacementBandScoreDto>(attempt.BreakdownJson);

        return new PlacementAttemptDto(
            attempt.Id,
            attempt.TargetLanguage.Value,
            attempt.InstructionLocale,
            attempt.Status,
            attempt.CurrentBand,
            answeredIds.Count,
            attempt.TotalPlannedQuestions,
            nextQuestion,
            readyToFinish,
            attempt.RecommendedLevel,
            attempt.ScorePercent,
            attempt.CorrectCount,
            attempt.Summary,
            strengths,
            focusAreas,
            breakdown,
            attempt.StartedAtUtc,
            attempt.CompletedAtUtc);
    }

    private static QuestionDef? SelectNextQuestion(string currentBand, HashSet<string> answeredIds)
    {
        var exact = SpanishAdaptiveBank.FirstOrDefault(q =>
            q.LevelBand.Equals(currentBand, StringComparison.OrdinalIgnoreCase) && !answeredIds.Contains(q.Id));
        if (exact is not null) return exact;

        var bandIdx = Array.IndexOf(OrderedBands, currentBand.ToUpperInvariant());
        if (bandIdx < 0) bandIdx = 1;

        for (var offset = 1; offset < OrderedBands.Length; offset++)
        {
            if (bandIdx + offset < OrderedBands.Length)
            {
                var higher = SpanishAdaptiveBank.FirstOrDefault(q =>
                    q.LevelBand == OrderedBands[bandIdx + offset] && !answeredIds.Contains(q.Id));
                if (higher is not null) return higher;
            }

            if (bandIdx - offset >= 0)
            {
                var lower = SpanishAdaptiveBank.FirstOrDefault(q =>
                    q.LevelBand == OrderedBands[bandIdx - offset] && !answeredIds.Contains(q.Id));
                if (lower is not null) return lower;
            }
        }

        return SpanishAdaptiveBank.FirstOrDefault(q => !answeredIds.Contains(q.Id));
    }

    private static string ComputeNextAdaptiveBand(string currentBand, bool wasCorrect)
    {
        var idx = Array.IndexOf(OrderedBands, currentBand.ToUpperInvariant());
        if (idx < 0) idx = 1;
        var nextIdx = wasCorrect
            ? Math.Min(OrderedBands.Length - 1, idx + 1)
            : Math.Max(0, idx - 1);
        return OrderedBands[nextIdx];
    }

    private static string DetermineRecommendedLevel(
        IReadOnlyList<AdaptivePlacementBandScoreDto> breakdown,
        int correct,
        int total,
        bool hasSelfNote)
    {
        var byBand = breakdown.ToDictionary(b => b.LevelCode, StringComparer.OrdinalIgnoreCase);

        if (byBand.TryGetValue("C1", out var c1) && c1.Correct >= 2 && correct >= total - 1 && hasSelfNote)
            return "C2";
        if (byBand.TryGetValue("C1", out c1) && c1.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 75)
            return "C1";
        if (byBand.TryGetValue("B2", out var b2) && b2.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 62)
            return "B2";
        if (byBand.TryGetValue("B1", out var b1) && b1.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 50)
            return "B1";
        if (byBand.TryGetValue("A2", out var a2) && a2.Correct >= 1 && correct * 100 / Math.Max(1, total) >= 35)
            return "A2";

        return "A1";
    }

    private static IReadOnlyList<T> DeserializeOrEmpty<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<T>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), "en", StringComparison.OrdinalIgnoreCase) ? "en" : "uk";
}
