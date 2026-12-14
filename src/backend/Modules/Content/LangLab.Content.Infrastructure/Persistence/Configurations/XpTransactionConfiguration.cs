using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class XpTransactionConfiguration : IEntityTypeConfiguration<XpTransaction>
{
    private const int EventTypeMaxLength = 32;
    private const string TableName = "XpTransactions";

    public void Configure(EntityTypeBuilder<XpTransaction> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.EventType).HasConversion<string>().HasMaxLength(EventTypeMaxLength).IsRequired();
        entity.Property(x => x.EventKey).HasMaxLength(ContentLimits.EventIdMaxLength).IsRequired();
        entity.Property(x => x.Timezone).HasMaxLength(ContentLimits.TimezoneMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.EventKey }).IsUnique();
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.LocalDate });
    }
}
