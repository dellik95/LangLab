using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Recovery;
using LangLab.Content.Infrastructure.Recovery;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> LearningAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(IdentitySchema.Name, IdentitySchema.MigrationsHistoryTable));
        await using var db = new ContentDbContext(Options<ContentDbContext>(ContentSchema.Name, ContentSchema.MigrationsHistoryTable));
        var accounts = new IdentityRecovery(identity);
        var account = await accounts.FindAccountAsync(target.Id, ct);
        if (account is null) return Review("Unavailable account or deletion in progress.");
        return await new LearningRecovery(db, time).RunAsync(target.Id, target.Language!,
            async () => await accounts.FindAccountAsync(target.Id, ct) == account,
            evidence => Preview(target, evidence, confirmation), ct);
    }
}
