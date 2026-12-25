using LangLab.Content.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class CompleteLessonCommandHandler(LessonProgressWriter writer)
{
    public async Task<Outcome<LessonCompletionResultDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        CompleteLessonRequest request,
        CancellationToken cancellationToken = default)
    {
        var change = new LessonChange(lessonId, ContentLimits.MaxProgressPercent, true, request.ActiveDurationSec,
            request.LastSectionId, request.StateJson, request.EventId, OccurredAtUtc: request.OccurredAtUtc,
            ExpectedGeneration: request.ExpectedGeneration, ExpectedLessonVersion: request.ExpectedLessonVersion);
        var result = await writer.SaveAsync(userId, change, cancellationToken);
        if (result.Value is DomainFailure error) return error;
        var saved = (LessonWriteResult)result.Value!;
        return saved.Completion;
    }
}
