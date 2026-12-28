namespace LangLab.Translation.Domain.Entities;

/// <summary>
/// Isolates high-frequency admission optimistic concurrency from admin policy edits
/// so normal translation traffic never triggers HTTP 409 conflicts on policy forms.
/// </summary>
public sealed class TranslationAdmissionState
{
    public required string Name { get; init; }
    public Guid Revision { get; private set; }
    public DateTimeOffset? LastProbeAtUtc { get; set; }

    public void Advance() => Revision = Guid.CreateVersion7();
}
