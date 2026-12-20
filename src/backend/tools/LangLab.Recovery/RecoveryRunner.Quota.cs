using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Recovery;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> QuotaAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var db = new AiDbContext(Options<AiDbContext>(AiSchema.Name, AiSchema.MigrationsHistoryTable));
        return await new QuotaRecovery(db, time).RunAsync(target.Id,
            evidence => Preview(target, evidence, confirmation), ct);
    }
}
