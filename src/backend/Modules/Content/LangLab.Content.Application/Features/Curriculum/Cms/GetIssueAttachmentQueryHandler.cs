using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class GetIssueAttachmentQueryHandler(IContentIssues repository)
{
    public async Task<Outcome<ContentIssueAttachment>> HandleAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        var attachment = await repository.FindIssueAttachmentByIdAsync(attachmentId, cancellationToken);
        if (attachment is null || attachment.ContentBytes.Length == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.MediaAssetNotFound,
                "Issue attachment not found.");
        }

        return attachment;
    }
}
