using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class UserLanguageStatsConfiguration : IEntityTypeConfiguration<UserLanguageStats>
{
    private const string TableName = "UserLanguageStats";

    private const string RowVersionColumn = "RowVersion";

    public void Configure(EntityTypeBuilder<UserLanguageStats> entity)
    {
        entity.ToTable(TableName);
        entity.Property<byte[]?>(RowVersionColumn).IsRowVersion();
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();

        entity.HasIndex(x => new { x.UserId, x.TargetLanguage }).IsUnique();
    }
}
