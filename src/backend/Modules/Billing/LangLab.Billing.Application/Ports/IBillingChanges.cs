namespace LangLab.Billing.Application;

public interface IBillingChanges
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
