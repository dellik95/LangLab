using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class DataRequest : Entity<Guid>
{
    public Guid OwnerId { get; private set; }
    public DataRequestType Type { get; private set; }
    public DataRequestStatus Status { get; private set; }
    public string? DownloadToken { get; private set; }
    public string? PayloadJson { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private DataRequest() { }

    public static DataRequest CreateExport(
        Guid ownerId,
        string downloadToken,
        string payloadJson,
        DateTimeOffset nowUtc,
        int retentionDays = 7)
    {
        return new DataRequest
        {
            Id = Guid.CreateVersion7(),
            OwnerId = ownerId,
            Type = DataRequestType.Export,
            Status = DataRequestStatus.Completed,
            DownloadToken = downloadToken,
            PayloadJson = payloadJson,
            ExpiresAtUtc = nowUtc.AddDays(Math.Max(1, retentionDays)),
            CompletedAtUtc = nowUtc,
            CreatedAtUtc = nowUtc
        };
    }

    public static DataRequest CreateDeletion(
        Guid ownerId,
        DateTimeOffset nowUtc)
    {
        return new DataRequest
        {
            // One deletion per account lifetime. Existing requests keep their original ids.
            Id = HashingHelpers.StableId($"identity:delete:v1:{ownerId:N}"),
            OwnerId = ownerId,
            Type = DataRequestType.Delete,
            Status = DataRequestStatus.Pending,
            DownloadToken = null,
            PayloadJson = null,
            ExpiresAtUtc = nowUtc.AddDays(30),
            CreatedAtUtc = nowUtc
        };
    }

    public void CompleteDeletion(DateTimeOffset now)
    {
        if (Type != DataRequestType.Delete || Status != DataRequestStatus.Pending)
            throw new InvalidOperationException("Expected a pending deletion request.");
        Status = DataRequestStatus.Completed;
        CompletedAtUtc = now;
    }

    public bool IsExpired(DateTimeOffset nowUtc) => nowUtc >= ExpiresAtUtc || Status == DataRequestStatus.Expired;

    public void ExpirePayload()
    {
        Status = DataRequestStatus.Expired;
        PayloadJson = null;
        DownloadToken = null;
    }
}
