using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Exercises;

public sealed class AdminExercisesHandler(IExerciseRepository repository)
{
    public async Task<PagedAdminExercisesResponse> SearchAsync(
        AdminExerciseSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var normalized = query with { Page = page, PageSize = pageSize };

        var (items, totalCount) = await repository.SearchAdminAsync(normalized, cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

        return new PagedAdminExercisesResponse(
            items.Select(MapAdminDto).ToArray(),
            page,
            pageSize,
            totalCount,
            totalPages);
    }

    public async Task<Outcome<AdminExerciseDto>> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var exercise = await repository.FindByIdWithDetailsAsync(id, cancellationToken);
        if (exercise is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Exercise not found.");
        }

        return MapAdminDto(exercise);
    }

    public async Task<Outcome<AdminExerciseDto>> CreateAsync(
        CreateAdminExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        var langOutcome = LanguageCode.Create(request.TargetLanguage);
        if (langOutcome.Value is DomainFailure langFailure)
        {
            return langFailure;
        }

        var levelOutcome = Level.Create(DefaultLocales.CefrScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var keyValidation = ValidateAnswerKeyForType(request.Type, request.AnswerKeyJson, request.Options);
        if (keyValidation is { } keyFailure)
        {
            return keyFailure;
        }

        var createOutcome = Exercise.Create(
            (LanguageCode)langOutcome.Value,
            request.InstructionLocale,
            (Level)levelOutcome.Value,
            request.Type,
            request.Difficulty,
            request.AccentPolicy,
            request.Topic,
            request.Prompt,
            request.Hint,
            request.Explanation,
            request.PayloadJson,
            request.AnswerKeyJson,
            request.Status,
            request.Direction,
            sourceKey: null,
            options: request.Options);

        if (createOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var exercise = (Exercise)createOutcome.Value;
        await repository.AddExerciseAsync(exercise, cancellationToken);
        if (request.LessonIds is { Count: > 0 })
        {
            await repository.AddLessonLinksAsync(exercise.Id, request.LessonIds, cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);

        var saved = await repository.FindByIdWithDetailsAsync(exercise.Id, cancellationToken) ?? exercise;
        return MapAdminDto(saved);
    }

    public async Task<Outcome<AdminExerciseDto>> UpdateAsync(
        Guid id,
        UpdateAdminExerciseRequest request,
        CancellationToken cancellationToken = default)
    {
        var exercise = await repository.FindByIdWithDetailsAsync(id, cancellationToken);
        if (exercise is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "Exercise not found.");
        }

        var levelOutcome = Level.Create(DefaultLocales.CefrScale, request.LevelCode);
        if (levelOutcome.Value is DomainFailure levelFailure)
        {
            return levelFailure;
        }

        var keyValidation = ValidateAnswerKeyForType(request.Type, request.AnswerKeyJson, request.Options);
        if (keyValidation is { } keyFailure)
        {
            return keyFailure;
        }

        var updateOutcome = exercise.Update(
            (Level)levelOutcome.Value,
            request.Type,
            request.Difficulty,
            request.AccentPolicy,
            request.Topic,
            request.Prompt,
            request.Hint,
            request.Explanation,
            request.PayloadJson,
            request.AnswerKeyJson,
            request.Status,
            request.ExpectedVersion,
            request.Direction,
            request.Options);

        if (updateOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        return MapAdminDto(exercise);
    }

    public async Task<CommandOutcome> ReplaceLessonExercisesAsync(
        Guid lessonId,
        ReplaceLessonExercisesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await repository.LessonExistsAsync(lessonId, cancellationToken))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var uniqueIds = request.ExerciseIds.Distinct().ToArray();
        if (uniqueIds.Length > 0)
        {
            var existing = await repository.GetByIdsWithDetailsAsync(uniqueIds, cancellationToken);
            if (existing.Count != uniqueIds.Length)
            {
                return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ExerciseNotFound, "One or more exercises were not found.");
            }
        }

        await repository.ReplaceLessonLinksAsync(lessonId, uniqueIds, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return Success.Value;
    }

    public static PublicExercisePromptDto ToPublicPrompt(Exercise ex)
    {
        JsonElement payload;
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(ex.PayloadJson) ? "{}" : ex.PayloadJson);
            payload = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var empty = JsonDocument.Parse("{}");
            payload = empty.RootElement.Clone();
        }

        return new PublicExercisePromptDto(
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
            !string.IsNullOrWhiteSpace(ex.Hint),
            ex.Hint,
            payload);
    }

    private static DomainFailure? ValidateAnswerKeyForType(
        ExerciseType type,
        string answerKeyJson,
        IReadOnlyList<string>? options)
    {
        if (string.IsNullOrWhiteSpace(answerKeyJson))
        {
            return ValidationFailure.ForField("answerKeyJson", "Answer key JSON is required.");
        }

        try
        {
            using var doc = JsonDocument.Parse(answerKeyJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return ValidationFailure.ForField("answerKeyJson", "Answer key must be a JSON object.");
            }

            switch (type)
            {
                case ExerciseType.MultipleChoice:
                    if (!root.TryGetProperty("correctIndex", out var idxProp) || !idxProp.TryGetInt32(out var idx))
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Multiple choice answer key requires a numeric 'correctIndex'.");
                    }

                    var optCount = options?.Count ?? 0;
                    if (optCount > 0 && (idx < 0 || idx >= optCount))
                    {
                        return ValidationFailure.ForField("answerKeyJson", "'correctIndex' is out of range for the provided options.");
                    }
                    break;

                case ExerciseType.TrueFalse:
                    if (!root.TryGetProperty("correct", out var tfProp) || tfProp.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    {
                        return ValidationFailure.ForField("answerKeyJson", "True/False answer key requires a boolean 'correct' field.");
                    }
                    break;

                case ExerciseType.FillInBlank:
                case ExerciseType.Translation:
                    if (!root.TryGetProperty("acceptedAnswers", out var ansProp) || ansProp.ValueKind != JsonValueKind.Array || ansProp.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Answer key requires a non-empty 'acceptedAnswers' array.");
                    }
                    break;

                case ExerciseType.WordOrder:
                    if (!root.TryGetProperty("orderedTokens", out var tokProp) || tokProp.ValueKind != JsonValueKind.Array || tokProp.GetArrayLength() < 2)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Word-order answer key requires 'orderedTokens' with at least 2 tokens.");
                    }
                    break;

                case ExerciseType.Matching:
                    if (!root.TryGetProperty("pairs", out var pairsProp) || pairsProp.ValueKind != JsonValueKind.Array || pairsProp.GetArrayLength() < 2)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Matching answer key requires 'pairs' with at least 2 pairs.");
                    }
                    break;

                case ExerciseType.Conjugation:
                    if (!root.TryGetProperty("rows", out var rowsProp) || rowsProp.ValueKind != JsonValueKind.Array || rowsProp.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Conjugation answer key requires a non-empty 'rows' array.");
                    }
                    break;

                case ExerciseType.Dictation:
                    var hasDictAnswers = root.TryGetProperty("acceptedAnswers", out var dictAns) && dictAns.ValueKind == JsonValueKind.Array && dictAns.GetArrayLength() > 0;
                    var hasAudioText = root.TryGetProperty("audioText", out var audioProp) && audioProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(audioProp.GetString());
                    if (!hasDictAnswers && !hasAudioText)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Dictation answer key requires 'acceptedAnswers' or 'audioText'.");
                    }
                    break;

                case ExerciseType.ReadingComprehension:
                    if (!root.TryGetProperty("questions", out var qProp) || qProp.ValueKind != JsonValueKind.Array || qProp.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Reading comprehension answer key requires a non-empty 'questions' array.");
                    }
                    break;

                case ExerciseType.ErrorCorrection:
                    if (!root.TryGetProperty("acceptedAnswers", out var errAns) || errAns.ValueKind != JsonValueKind.Array || errAns.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Error correction answer key requires a non-empty 'acceptedAnswers' array.");
                    }
                    break;

                case ExerciseType.FreeWriting:
                case ExerciseType.RoleplayPrompt:
                case ExerciseType.SpokenResponse:
                    // Open-ended AI-graded exercises only require a valid JSON rubric/key object.
                    break;
            }
        }
        catch (JsonException)
        {
            return ValidationFailure.ForField("answerKeyJson", "Answer key must be valid JSON.");
        }

        return null;
    }

    private static AdminExerciseDto MapAdminDto(Exercise e) =>
        new(
            e.Id,
            e.TargetLanguage.Value,
            e.InstructionLocale,
            e.LevelScale,
            e.LevelCode,
            e.Type,
            e.Difficulty,
            e.AccentPolicy,
            e.Direction,
            e.Topic,
            e.Prompt,
            e.Hint,
            e.Explanation,
            e.PayloadJson,
            e.AnswerKeyJson,
            e.Status,
            e.Version,
            e.Options.OrderBy(o => o.Position).Select(o => o.Text).ToArray(),
            e.LessonLinks.Select(l => l.LessonId).ToArray(),
            e.CreatedAtUtc,
            e.UpdatedAtUtc ?? e.CreatedAtUtc);
}
