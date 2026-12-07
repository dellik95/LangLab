using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Privacy;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LangLab.Api.Privacy;

public sealed record CreateDataRequestInput(
    DataRequestType Type,
    string? CurrentPassword = null);

public sealed record DataRequestDto(
    Guid Id,
    string Type,
    string Status,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    string? DownloadUrl,
    bool IsExpired);

public sealed record DataRequestDownloadResult(
    int StatusCode,
    string? PayloadJson = null,
    string? FileName = null,
    string? ErrorMessage = null);

public sealed class PrivacyDataRequestService(
    IdentityDbContext identityDb,
    IEnumerable<IDataRetentionHandler> retentionHandlers,
    IPasswordHasherService passwordHasher,
    IOptions<DataRetentionPolicyOptions> retentionOptions,
    IClock clock)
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
        var requests = await identityDb.DataRequests
            .AsNoTracking()
            .Where(r => r.OwnerId == userId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(20)
            .ToListAsync(cancellationToken);

        return requests.Select(r => MapDto(r, nowUtc)).ToArray();
    }

    public async Task<DataRequestDto?> GetOwnByIdAsync(
        Guid userId,
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        var req = await identityDb.DataRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == requestId && r.OwnerId == userId, cancellationToken);

        return req is null ? null : MapDto(req, clock.UtcNow);
    }

    public async Task<(DataRequestDto? Result, string? ErrorMessage, int StatusCode)> CreateAsync(
        Guid userId,
        CreateDataRequestInput input,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var user = await identityDb.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || user.Status == UserStatus.Deleted)
        {
            return (null, "Account not found.", StatusCodes.Status404NotFound);
        }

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

            identityDb.DataRequests.Add(request);
            identityDb.AuditEntries.Add(AuditEntry.Create(
                userId,
                userId,
                AuditAction.DataExportRequested,
                null,
                JsonSerializer.Serialize(new { requestId = request.Id, expiresAtUtc = request.ExpiresAtUtc }),
                traceId,
                nowUtc));

            await identityDb.SaveChangesAsync(cancellationToken);
            return (MapDto(request, nowUtc), null, StatusCodes.Status201Created);
        }

        // Account deletion requires re-authentication via currentPassword (#96)
        if (string.IsNullOrWhiteSpace(input.CurrentPassword)
            || !passwordHasher.VerifyPassword(user.PasswordHash, input.CurrentPassword))
        {
            return (null, "Current password confirmation is required and must match.", StatusCodes.Status400BadRequest);
        }

        var deletionSummary = new List<UserDeletionResult>();
        foreach (var handler in retentionHandlers)
        {
            var res = await handler.DeleteOrAnonymizeUserDataAsync(userId, nowUtc, cancellationToken);
            deletionSummary.Add(res);
        }

        var deleteRequest = DataRequest.CreateDeletion(userId, nowUtc);
        identityDb.DataRequests.Add(deleteRequest);
        identityDb.AuditEntries.Add(AuditEntry.Create(
            userId,
            userId,
            AuditAction.AccountDeleted,
            null,
            JsonSerializer.Serialize(new { requestId = deleteRequest.Id, modules = deletionSummary }),
            traceId,
            nowUtc));

        await identityDb.SaveChangesAsync(cancellationToken);
        return (MapDto(deleteRequest, nowUtc), null, StatusCodes.Status200OK);
    }

    public async Task<DataRequestDownloadResult> DownloadExportAsync(
        Guid userId,
        Guid requestId,
        string? token,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var req = await identityDb.DataRequests
            .SingleOrDefaultAsync(r => r.Id == requestId, cancellationToken);

        if (req is null || req.OwnerId != userId)
        {
            return new DataRequestDownloadResult(StatusCodes.Status404NotFound, ErrorMessage: "Data request not found.");
        }

        if (req.Type != DataRequestType.Export)
        {
            return new DataRequestDownloadResult(StatusCodes.Status400BadRequest, ErrorMessage: "This request is not a data export.");
        }

        if (req.IsExpired(nowUtc) || string.IsNullOrWhiteSpace(req.PayloadJson))
        {
            if (req.Status != DataRequestStatus.Expired || req.PayloadJson is not null)
            {
                req.ExpirePayload();
                await identityDb.SaveChangesAsync(cancellationToken);
            }
            return new DataRequestDownloadResult(StatusCodes.Status410Gone, ErrorMessage: "Export link has expired.");
        }

        var providedToken = token?.Trim();
        if (string.IsNullOrWhiteSpace(req.DownloadToken)
            || string.IsNullOrWhiteSpace(providedToken)
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(req.DownloadToken),
                Encoding.UTF8.GetBytes(providedToken)))
        {
            return new DataRequestDownloadResult(StatusCodes.Status403Forbidden, ErrorMessage: "Invalid export token.");
        }

        var fileName = $"langlab-data-export-{req.CreatedAtUtc:yyyyMMdd}.json";
        return new DataRequestDownloadResult(StatusCodes.Status200OK, req.PayloadJson, fileName);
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
