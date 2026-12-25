using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Knowledge.Infrastructure.Persistence;

namespace LangLab.Knowledge.Infrastructure.Retention;

public sealed class KnowledgeDataRetentionHandler(KnowledgeDbContext dbContext) : IDataRetentionHandler
{
    public string ModuleName => "Knowledge";

    public Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new DataPurgeResult(ModuleName, 0, 0));

    public Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new UserDataExportSection(ModuleName, new { indexedUserData = false }));

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        if (receipt is not null)
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var created = new DeletionReceipt(requestId, 0, 0);
        dbContext.Add(created);
        var saved = await dbContext.SaveDeletionAsync(created, cancellationToken);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
