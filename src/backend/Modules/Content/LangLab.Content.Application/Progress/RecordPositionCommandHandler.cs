using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Progress;

public sealed class RecordPositionCommandHandler(LessonProgressWriter writer)
{
    public async Task<Outcome<LessonPositionResultDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        RecordLessonPositionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var change = new LessonChange(lessonId, request.ProgressPercent, false, request.ActiveDurationSec,
            request.LastSectionId, null, request.EventId);
        var result = await writer.SaveAsync(userId, change, preferences, cancellationToken);
        if (result.Value is DomainFailure error) return error;
        var saved = (LessonWriteResult)result.Value!;
        return saved.Position;
    }
}
