using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ImportMap : Entity<Guid>
{
    private ImportMap() { }

    public string SourceKey { get; private set; } = string.Empty;
    public string SourceHash { get; private set; } = string.Empty;
    public Guid TargetId { get; private set; }
    public ImportEntityType TargetEntityType { get; private set; }
    public DateTimeOffset ImportedAtUtc { get; private set; }
    public bool HasManualEdits { get; private set; }

    public static ImportMap Create(
        string sourceKey,
        string sourceHash,
        Guid targetId,
        ImportEntityType entityType,
        DateTimeOffset importedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        SourceKey = sourceKey,
        SourceHash = sourceHash,
        TargetId = targetId,
        TargetEntityType = entityType,
        ImportedAtUtc = importedAtUtc,
        HasManualEdits = false
    };

    public void RecordReimport(string sourceHash, DateTimeOffset importedAtUtc)
    {
        SourceHash = sourceHash;
        ImportedAtUtc = importedAtUtc;
    }

    public void MarkManuallyEdited() => HasManualEdits = true;
}
