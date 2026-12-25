using System.Text.Json;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class CreatePrivateSessionFromSpecsCommandHandler(
    IExerciseRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Guid> HandleAsync(
        Guid userId,
        string targetLanguageCode,
        string mode,
        IReadOnlyList<LangLab.Content.Contracts.PrivateExerciseItemSpec> items,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (existing?.UserId == userId) return existing.Id;

        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(targetLanguageCode);
        var targetLanguage = LanguageCode.FromTrusted(langCode);

        var session = ExerciseSession.Create(
            userId,
            targetLanguage,
            string.IsNullOrWhiteSpace(mode) ? "ai-personal" : mode,
            nowUtc,
            lessonId: null,
            courseSlug: null,
            sessionId: sessionId);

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

        await repository.CreatePrivateSessionOnceAsync(session, cancellationToken);
        return session.Id;
    }
}
