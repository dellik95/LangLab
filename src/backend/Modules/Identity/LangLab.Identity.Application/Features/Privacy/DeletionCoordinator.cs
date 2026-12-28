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

internal sealed class DeletionCoordinator(IPrivacyRequestRepository requests,
    IEnumerable<IDataRetentionHandler> retentionHandlers, IClock clock)
{
    internal async Task<DataRequest> CompleteAsync(DataRequest deletion, string traceId, CancellationToken ct)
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
}
