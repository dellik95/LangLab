using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Translation.Infrastructure.Persistence.Configurations;

internal sealed class TranslationProviderSettingsConfiguration : IEntityTypeConfiguration<TranslationProviderSettings>
{
    private const int PricePerMillionPrecision = 12;

    private const string AzureProvider = "Azure";
    private const string GoogleProvider = "Google";
    private const string AiProvider = "AI";
    private const int AzureMonthlyCharacterLimit = 2_000_000;
    private const int GoogleMonthlyCharacterLimit = 450_000;
    private const int AzurePriority = 1;
    private const int GooglePriority = 2;
    private const int AiPriority = 3;

    public void Configure(EntityTypeBuilder<TranslationProviderSettings> entity)
    {
        entity.HasKey(x => x.Name);
        entity.Property(x => x.PolicyRevision).IsConcurrencyToken();
        entity.Property(x => x.PolicyHistoryJson).HasDefaultValue("[]");
        entity.Property(x => x.PricePerMillion).HasPrecision(PricePerMillionPrecision, TranslationLimits.PriceScale);
        entity.HasData(
            new TranslationProviderSettings { Name = AzureProvider, Priority = AzurePriority, MonthlyCharacterLimit = AzureMonthlyCharacterLimit },
            new TranslationProviderSettings { Name = GoogleProvider, Priority = GooglePriority, MonthlyCharacterLimit = GoogleMonthlyCharacterLimit },
            new TranslationProviderSettings { Name = AiProvider, Priority = AiPriority });
    }
}
