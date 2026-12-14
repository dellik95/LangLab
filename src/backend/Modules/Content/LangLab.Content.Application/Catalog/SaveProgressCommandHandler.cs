using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Progress;

namespace LangLab.Content.Application.Catalog;

public sealed class SaveProgressCommandHandler(LessonProgressWriter writer)
{
    public async Task<Outcome<LessonProgressDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        SaveLessonProgressRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var change = new LessonChange(lessonId, request.ProgressPercent, request.IsCompleted, request.ActiveDurationSec,
            request.LastSectionId, request.StateJson, request.EventId, request.ResetTrainer, request.OccurredAtUtc,
            request.ExpectedGeneration);
        var result = await writer.SaveAsync(userId, change, preferences, cancellationToken);
        if (result.Value is DomainFailure error) return error;
        var saved = (LessonWriteResult)result.Value!;
        return LessonPlayerMapping.ToDto(saved.Progress);
    }
}
