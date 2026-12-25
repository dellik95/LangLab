using LangLab.Ai.Contracts;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure.Persistence;

public sealed class TranslationOperationsService(
    TranslationDbContext db,
    IOptions<TranslationOptions> config,
    AiChatStatus? aiChat = null) : ITranslationOperations
{
    public async Task<List<TranslationProviderStatus>> GetProviderStatusesAsync(CancellationToken ct)
    {
        var statuses = await db.Set<TranslationProviderSettings>().Select(p => new
        {
            p.Name,
            p.Enabled,
            LastStatus = db.Set<TranslationAttempt>().Where(a => a.Provider == p.Name)
                .OrderByDescending(a => a.StartedAtUtc).Select(a => a.Status).FirstOrDefault()
        }).ToListAsync(ct);
        return statuses.Select(p => new TranslationProviderStatus(
            p.Name, p.Enabled, IsConfigured(p.Name, config.Value, aiChat?.ChatConfigured == true), p.LastStatus)).ToList();
    }

    private static bool IsConfigured(string name, TranslationOptions options, bool aiChatConfigured) => name switch
    {
        TranslationProviderNames.Azure => !string.IsNullOrWhiteSpace(options.Azure.Key),
        TranslationProviderNames.Google => !string.IsNullOrWhiteSpace(options.Google.Project),
        TranslationProviderNames.Ai => aiChatConfigured,
        _ => false
    };
}
