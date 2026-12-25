using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class RecordPositionCommandHandler(LessonProgressWriter writer)
{
    public async Task<Outcome<LessonPositionResultDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        RecordLessonPositionRequest request,
        CancellationToken cancellationToken = default)
    {
        var change = new LessonChange(lessonId, request.ProgressPercent, false, request.ActiveDurationSec,
            request.LastSectionId, null, request.EventId, OccurredAtUtc: request.OccurredAtUtc,
            ExpectedGeneration: request.ExpectedGeneration, ExpectedLessonVersion: request.ExpectedLessonVersion);
        var result = await writer.SaveAsync(userId, change, cancellationToken);
        if (result.Value is DomainFailure error) return error;
        var saved = (LessonWriteResult)result.Value!;
        return saved.Position;
    }
}
