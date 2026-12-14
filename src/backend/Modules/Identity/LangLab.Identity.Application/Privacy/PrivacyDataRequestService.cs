using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace LangLab.Identity.Application.Privacy;

public sealed class PrivacyDataRequestService(
    IPrivacyRequestRepository requests,
    IEnumerable<IDataRetentionHandler> retentionHandlers,
    IPasswordHasherService passwordHasher,
    IOptions<DataRetentionPolicyOptions> retentionOptions,
    IClock clock,
    ILogger<PrivacyDataRequestService> logger)
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task<IReadOnlyList<DataRequestDto>> ListOwnAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var rows = await requests.ListOwnAsync(userId, cancellationToken);

        return rows.Select(r => MapDto(r, nowUtc)).ToArray();
    }

    public async Task<DataRequestDto?> GetOwnByIdAsync(
        Guid userId,
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        var req = await requests.FindOwnAsync(userId, requestId, cancellationToken);

        return req is null ? null : MapDto(req, clock.UtcNow);
    }

    public async Task<(DataRequestDto? Result, string? ErrorMessage, PrivacyResultKind Kind)> CreateAsync(
        Guid userId,
        CreateDataRequestInput input,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var user = await requests.FindUserAsync(userId, cancellationToken);

        if (user is null || user.Status == UserStatus.Deleted)
        {
            return (null, "Account not found.", PrivacyResultKind.Missing);
        }

        if (!Enum.IsDefined(input.Type)) return (null, "Unknown data request type.", PrivacyResultKind.Invalid);

        if (input.Type == DataRequestType.Export)
        {
            var sections = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var handler in retentionHandlers)
            {
                var section = await handler.ExportUserDataAsync(userId, cancellationToken);
                sections[section.ModuleName] = section.Data;
            }

            var archive = new
            {
                schemaVersion = "1.0",
                exportedAtUtc = nowUtc,
                ownerId = userId,
                retentionPolicyDays = new
                {
                    aiTranslationHistory = retentionOptions.Value.AiTranslationHistoryDays,
                    pronunciationAudio = retentionOptions.Value.PronunciationAudioDays,
                    dataExportArchive = retentionOptions.Value.DataExportArchiveDays,
                    expiredAuthTokensGrace = retentionOptions.Value.ExpiredAuthTokensGraceDays,
                    securityAuditLogs = retentionOptions.Value.SecurityAuditLogDays
                },
                modules = sections
            };

            var payloadJson = JsonSerializer.Serialize(archive, ExportJsonOptions);
            var downloadToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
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
            return (MapDto(request, nowUtc), null, PrivacyResultKind.Created);
        }

        // Account deletion requires re-authentication via currentPassword (#96)
        if (string.IsNullOrWhiteSpace(input.CurrentPassword)
            || !passwordHasher.VerifyPassword(user.PasswordHash, input.CurrentPassword))
        {
            return (null, "Current password confirmation is required and must match.", PrivacyResultKind.Invalid);
        }

        var deletion = await requests.FindPendingDeletionAsync(userId, cancellationToken);
        if (deletion is null)
        {
            deletion = DataRequest.CreateDeletion(userId, nowUtc);
            user.Block();
            if (!await requests.TryStartDeletionAsync(deletion, cancellationToken))
            {
                var winner = await requests.FindOwnAsync(userId, deletion.Id, cancellationToken);
                if (winner is null) return (null, "Account not found.", PrivacyResultKind.Missing);
                return (MapDto(winner, clock.UtcNow), null, winner.Status == DataRequestStatus.Completed
                    ? PrivacyResultKind.Completed : PrivacyResultKind.Accepted);
            }
        }

        var pending = MapDto(deletion, nowUtc);
        try
        {
            deletion = await CompleteDeletionAsync(deletion, traceId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Confirmed deletion {RequestId} is pending recovery", deletion.Id);
            return (pending, null, PrivacyResultKind.Accepted);
        }
        return (MapDto(deletion, clock.UtcNow), null, PrivacyResultKind.Completed);
    }

    public async Task ResumeDeletionAsync(Guid owner, CancellationToken ct)
    {
        if (await requests.FindPendingDeletionAsync(owner, ct) is { } deletion)
            await CompleteDeletionAsync(deletion, deletion.Id.ToString(), ct);
    }

    private async Task<DataRequest> CompleteDeletionAsync(DataRequest deletion, string traceId, CancellationToken ct)
    {
        var summary = new List<UserDeletionResult>();
        foreach (var handler in retentionHandlers.OrderBy(h => h.ModuleName == "Identity"))
        {
            summary.Add(await handler.DeleteOrAnonymizeUserDataAsync(deletion.Id, deletion.OwnerId, deletion.CreatedAtUtc, ct));
        }

        // A competing module commit may have caused the context to discard its stale snapshot.
        deletion = await requests.FindOwnAsync(deletion.OwnerId, deletion.Id, ct)
            ?? throw new InvalidOperationException("The confirmed deletion request is missing.");
        if (deletion.Status == DataRequestStatus.Completed) return deletion;

        var now = clock.UtcNow;
        deletion.CompleteDeletion(now);
        var audit = AuditEntry.Create(deletion.OwnerId, deletion.OwnerId, AuditAction.AccountDeleted, null,
            JsonSerializer.Serialize(new { requestId = deletion.Id, modules = summary }), traceId, now);
        await requests.SaveCompletionAsync(deletion, audit, ct);
        return deletion;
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

    private static DataRequestDto MapDto(DataRequest req, DateTimeOffset nowUtc)
    {
        var expired = req.Type == DataRequestType.Export && req.IsExpired(nowUtc);
        var downloadUrl = req.Type == DataRequestType.Export && !expired && !string.IsNullOrWhiteSpace(req.DownloadToken)
            ? $"/api/me/data-requests/{req.Id}/download?token={req.DownloadToken}"
            : null;

        return new DataRequestDto(
            req.Id,
            req.Type.ToString(),
            expired ? DataRequestStatus.Expired.ToString() : req.Status.ToString(),
            req.ExpiresAtUtc,
            req.CompletedAtUtc,
            req.CreatedAtUtc,
            downloadUrl,
            expired);
    }
}
