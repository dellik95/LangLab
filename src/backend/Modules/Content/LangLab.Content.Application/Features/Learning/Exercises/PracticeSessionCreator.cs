using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class PracticeSessionCreator(IExerciseRepository repository)
{
    public async Task<ExerciseSessionDto> CreateAsync(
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
}
