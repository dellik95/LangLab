using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Application.Features.Privacy;

internal sealed class PrivacyExports(IPrivacyRequestRepository requests, IEnumerable<IDataRetentionHandler> retentionHandlers,
    IOptions<DataRetentionPolicyOptions> retentionOptions, IClock clock)
{
    private const int DownloadTokenBytes = 24;
    public async Task<DataRequest> CreateAsync(Guid userId, DateTimeOffset nowUtc, string traceId, CancellationToken cancellationToken)
    {
        var payloadJson = await PrivacyArchive.BuildAsync(userId, nowUtc, retentionOptions.Value, retentionHandlers, cancellationToken);
        var downloadToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(DownloadTokenBytes)).ToLowerInvariant();
        var request = DataRequest.CreateExport(
            userId,
            downloadToken,
            payloadJson,
            nowUtc,
            retentionOptions.Value.DataExportArchiveDays);

        requests.Add(request);
        requests.Audit(AuditEntry.Create(
            userId,
            userId,
            AuditAction.DataExportRequested,
            null,
            JsonSerializer.Serialize(new { requestId = request.Id, expiresAtUtc = request.ExpiresAtUtc }),
            traceId,
            nowUtc));

        await requests.SaveChangesAsync(cancellationToken);
        return request;
    }

    public async Task<DataRequestDownloadResult> DownloadExportAsync(
        Guid userId,
        Guid requestId,
        string? token,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var req = await requests.FindOwnAsync(userId, requestId, cancellationToken);

        if (req is null || req.OwnerId != userId)
        {
            return new DataRequestDownloadResult(PrivacyResultKind.Missing, ErrorMessage: "Data request not found.");
        }

        if (req.Type != DataRequestType.Export)
        {
            return new DataRequestDownloadResult(PrivacyResultKind.Invalid, ErrorMessage: "This request is not a data export.");
        }

        if (req.IsExpired(nowUtc) || string.IsNullOrWhiteSpace(req.PayloadJson))
        {
            if (req.Status != DataRequestStatus.Expired || req.PayloadJson is not null)
            {
                req.ExpirePayload();
                await requests.SaveChangesAsync(cancellationToken);
            }
            return new DataRequestDownloadResult(PrivacyResultKind.Expired, ErrorMessage: "Export link has expired.");
        }

        var providedToken = token?.Trim();
        if (string.IsNullOrWhiteSpace(req.DownloadToken)
            || string.IsNullOrWhiteSpace(providedToken)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(req.DownloadToken),
                Encoding.UTF8.GetBytes(providedToken)))
        {
            return new DataRequestDownloadResult(PrivacyResultKind.Forbidden, ErrorMessage: "Invalid export token.");
        }

        var fileName = $"langlab-data-export-{req.CreatedAtUtc:yyyyMMdd}.json";
        return new DataRequestDownloadResult(PrivacyResultKind.Completed, req.PayloadJson, fileName);
    }
}
