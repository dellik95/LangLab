namespace LangLab.Identity.Contracts;

public interface IUserBillingPlanSync
{
    Task SyncUserPlanAsync(Guid userId, string planCode, CancellationToken cancellationToken = default);
}
