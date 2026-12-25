using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

internal static class LessonPlayerMapping
{
    internal static LessonProgressDto ToDto(LessonProgress progress) =>
        new(
            progress.LessonId,
            progress.ProgressPercent,
            progress.IsCompleted,
            progress.StateJson,
            progress.UpdatedAtUtc,
            progress.CompletedAtUtc,
            progress.TrainerGeneration,
            progress.LastSectionId,
            progress.ActiveDurationSec);
}
