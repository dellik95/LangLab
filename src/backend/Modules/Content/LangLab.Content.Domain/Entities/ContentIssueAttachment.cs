using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Content.Domain.Entities;

public sealed class ContentIssueAttachment : Entity<Guid>
{
    public Guid LessonId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string MimeType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;
    public byte[] ContentBytes { get; private set; } = [];
    public Guid UploadedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentIssueAttachment() { }

    public static ContentIssueAttachment Create(
        Guid id,
        Guid lessonId,
        string fileName,
        string mimeType,
        long sizeBytes,
        string sha256,
        byte[] contentBytes,
        Guid uploadedBy,
        DateTimeOffset createdAtUtc)
    {
        return new ContentIssueAttachment
        {
            Id = id == Guid.Empty ? Guid.CreateVersion7() : id,
            LessonId = lessonId,
            FileName = fileName.Trim(),
            MimeType = mimeType.Trim().ToLowerInvariant(),
            SizeBytes = Math.Max(0, sizeBytes),
            Sha256 = sha256.Trim().ToLowerInvariant(),
            ContentBytes = contentBytes,
            UploadedBy = uploadedBy,
            CreatedAtUtc = createdAtUtc,
        };
    }
}
