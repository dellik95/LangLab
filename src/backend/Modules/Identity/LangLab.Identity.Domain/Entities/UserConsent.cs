using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class UserConsent : Entity<Guid>
{
    private UserConsent() { }

    public Guid UserId { get; private set; }
    public ConsentDocumentType DocumentType { get; private set; }
    public string DocumentVersion { get; private set; } = string.Empty;
    public DateTimeOffset AcceptedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }
    public string IpHash { get; private set; } = string.Empty;

    public static UserConsent Create(
        Guid userId,
        ConsentDocumentType documentType,
        string documentVersion,
        DateTimeOffset acceptedAtUtc,
        string ipHash) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        DocumentType = documentType,
        DocumentVersion = documentVersion,
        AcceptedAtUtc = acceptedAtUtc,
        IpHash = ipHash
    };
}
