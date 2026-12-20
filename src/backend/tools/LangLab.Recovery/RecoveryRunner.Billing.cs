using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Recovery;
using LangLab.Billing.Infrastructure.Recovery;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> BillingAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(IdentitySchema.Name, IdentitySchema.MigrationsHistoryTable));
        await using var billing = new BillingDbContext(Options<BillingDbContext>(BillingSchema.Name, BillingSchema.MigrationsHistoryTable));
        var accounts = new IdentityRecovery(identity);
        var account = await accounts.FindAccountAsync(target.Id, ct);
        if (account is null) return Review("Unavailable account or deletion in progress.");
        return await new BillingRecovery(billing, time).RunAsync(target.Id, account.PlanCode, account.BillingPlanRevision, confirmation,
            async () => await accounts.FindAccountAsync(target.Id, ct) == account,
            evidence => Preview(target, evidence, confirmation), ct);
    }
}
