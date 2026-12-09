using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Placement;

internal static class PlacementAssessment
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    internal static readonly string[] OrderedBands = ["A1", "A2", "B1", "B2", "C1"];

    internal sealed record QuestionDef(
        string Id,
        string LevelBand,
        string Skill,
        string PromptUk,
        string PromptEn,
        string? Context,
        IReadOnlyList<string> Options,
        int CorrectIndex, string Kind = "choice", string? Expected = null);

    internal static readonly QuestionDef[] MixedBank =
    [
        new("mix-1", "A1", "vocabulary", "Виберіть картку з привітанням.", "Pick the greeting card.", null, ["Agua", "Hola", "Pan"], 1, "cards"),
        new("mix-2", "A1", "vocabulary", "Яку картку ви показали б, щоб подякувати?", "Which card would you use to say thank you?", null, ["Gracias", "Adiós", "Perdón"], 0, "cards"),
        new("mix-3", "A1", "grammar", "Оберіть правильну відповідь.", "Choose the correct answer.", "Yo ___ estudiante.", ["es", "son", "soy"], 2),
        new("mix-4", "A2", "grammar", "Вставте пропущену форму gustar.", "Insert the missing form of gustar.", "A mí me ___ mucho los viajes.", [], -1, "gap", "gustan"),
        new("mix-5", "B1", "grammar", "Вставте пропущену форму tener.", "Insert the missing form of tener.", "Espero que tú ___ un buen viaje.", [], -1, "gap", "tengas"),
        new("mix-6", "B1", "writing", "Завершіть фразу іспанською та поясніть свою думку.", "Finish the phrase in Spanish and give a reason.", "Si pudiera viajar mañana, …", [], -1, "phrase"),
        new("mix-7", "B2", "writing", "Друг хоче змінити роботу. Напишіть йому пораду іспанською та порівняйте два варіанти.", "A friend wants to change jobs. Write advice in Spanish and compare two options.", null, [], -1, "writing"),
        new("mix-8", "C1", "writing", "Чи варто обмежити автомобільний рух у центрі міста? Сформулюйте позицію іспанською, розгляньте заперечення й запропонуйте компроміс.", "Should cities restrict cars downtown? Argue your position in Spanish, consider an objection and propose a compromise.", null, [], -1, "writing")
    ];

    internal static readonly IReadOnlyList<QuestionDef> SpanishAdaptiveBank =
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

    internal static PlacementAttemptDto MapDto(PlacementAttempt attempt)
    {
        var answeredIds = attempt.Answers
            .Select(a => a.QuestionId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var readyToFinish = attempt.Status == PlacementAttemptStatus.InProgress &&
                            (answeredIds.Count >= attempt.TotalPlannedQuestions || answeredIds.Count >= SpanishAdaptiveBank.Count);

        AdaptivePlacementQuestionDto? nextQuestion = null;
        if (attempt.Status == PlacementAttemptStatus.InProgress && !readyToFinish)
        {
            var nextDef = attempt.UsesMixedTest ? MixedBank.FirstOrDefault(q => !answeredIds.Contains(q.Id)) : SelectNextQuestion(attempt.CurrentBand, answeredIds);
            if (nextDef is not null)
            {
                var isEn = string.Equals(attempt.InstructionLocale, "en", StringComparison.OrdinalIgnoreCase);
                nextQuestion = new AdaptivePlacementQuestionDto(
                    nextDef.Id,
                    nextDef.LevelBand,
                    nextDef.Skill,
                    isEn ? nextDef.PromptEn : nextDef.PromptUk,
                    nextDef.Context,
                    nextDef.Options, nextDef.Kind, attempt.UsesMixedTest);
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
            attempt.CompletedAtUtc,
            attempt.UsesMixedTest && attempt.Status == PlacementAttemptStatus.Completed);
    }

    internal static QuestionDef? SelectNextQuestion(string currentBand, HashSet<string> answeredIds)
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

    internal static IReadOnlyList<T> DeserializeOrEmpty<T>(string json)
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

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
