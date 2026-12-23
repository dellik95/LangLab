using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class TranslationAdmissionStateConfiguration : IEntityTypeConfiguration<TranslationAdmissionState>
{
    public void Configure(EntityTypeBuilder<TranslationAdmissionState> entity)
    {
        entity.HasKey(x => x.Name);
        entity.Property(x => x.Name).HasMaxLength(32).IsUnicode(false);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.HasData(
            new TranslationAdmissionState { Name = TranslationProviderNames.Azure },
            new TranslationAdmissionState { Name = TranslationProviderNames.Google });
    }
}
