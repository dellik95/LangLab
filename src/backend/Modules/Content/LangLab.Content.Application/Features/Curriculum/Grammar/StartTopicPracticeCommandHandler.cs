using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Exercises;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Curriculum.Grammar.GrammarRules;

namespace LangLab.Content.Application.Features.Curriculum.Grammar;

public sealed class StartTopicPracticeCommandHandler(
    IGrammarRepository grammarRepository,
    IExerciseRepository exerciseRepository,
    PracticeSessionCreator sessions,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<ExerciseSessionDto>> HandleAsync(
        Guid userId,
        string? targetLanguage,
        string slug,
        CancellationToken cancellationToken = default)
    {
        var lang = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguage));
        var topic = await grammarRepository.FindBySlugAsync(lang, slug.Trim().ToLowerInvariant(), includeDrafts: false, cancellationToken);
        if (topic is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.GrammarTopicNotFound, "Grammar topic not found.");
        }

        var linkedIds = topic.ExerciseLinks.OrderBy(l => l.Position).Select(l => l.ExerciseId).ToArray();
        IReadOnlyList<Exercise> selected = [];
        if (linkedIds.Length > 0)
        {
            selected = (await exerciseRepository.GetByIdsWithDetailsAsync(linkedIds, cancellationToken))
                .Where(e => e.Status == PublicationStatus.Published)
                .ToArray();
        }

        if (selected.Count == 0)
        {
            var pool = await exerciseRepository.GetPublishedExercisesAsync(lang, levelCode: topic.LevelCode, cancellationToken: cancellationToken);
            if (pool.Count == 0)
            {
                pool = await exerciseRepository.GetPublishedExercisesAsync(lang, cancellationToken: cancellationToken);
            }

            selected = pool.Take(6).ToArray();
        }

        if (selected.Count == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.SessionNoExercisesAvailable,
                "No practice exercises are available for this grammar topic yet.");
        }

        return await sessions.CreateAsync(
            userId,
            lang,
            selected,
            mode: $"grammar:{topic.Slug}",
            _timeProvider.GetUtcNow(),
            cancellationToken);
    }
}
