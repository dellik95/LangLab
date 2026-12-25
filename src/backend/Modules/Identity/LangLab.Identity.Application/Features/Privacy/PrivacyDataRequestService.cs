using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Application.Features.Privacy;

public sealed class PrivacyDataRequestService(
    IPrivacyRequestRepository requests,
    IEnumerable<IDataRetentionHandler> retentionHandlers,
    IPasswordHasherService passwordHasher,
    IOptions<DataRetentionPolicyOptions> retentionOptions,
    IClock clock,
    ILogger<PrivacyDataRequestService> logger)
{
    private readonly PrivacyExports exports = new(requests, retentionHandlers, retentionOptions, clock);
    private readonly DeletionCoordinator deletions = new(requests, retentionHandlers, clock);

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
            var request = await exports.CreateAsync(userId, nowUtc, traceId, cancellationToken);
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
            deletion = await deletions.CompleteAsync(deletion, traceId, cancellationToken);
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
            await deletions.CompleteAsync(deletion, deletion.Id.ToString(), ct);
    }

    public Task<DataRequestDownloadResult> DownloadExportAsync(Guid userId, Guid requestId, string? token,
        CancellationToken cancellationToken = default) => exports.DownloadExportAsync(userId, requestId, token, cancellationToken);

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
