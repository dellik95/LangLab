using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Speech.Infrastructure.Persistence;

namespace LangLab.Speech.Infrastructure.Retention;

public sealed class SpeechDataRetentionHandler(SpeechDbContext dbContext) : IDataRetentionHandler
{
    public string ModuleName => "Speech";

    public async Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var expired = await GenerationWork.PurgeExpiredAsync(dbContext, nowUtc, policy.BatchSize, cancellationToken);
        return new DataPurgeResult(ModuleName, expired, 0);
    }

    public Task<UserDataExportSection> ExportUserDataAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new UserDataExportSection(ModuleName, new { contentAddressedOnly = true }));

    public Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new UserDeletionResult(ModuleName, 0, 0));
}
