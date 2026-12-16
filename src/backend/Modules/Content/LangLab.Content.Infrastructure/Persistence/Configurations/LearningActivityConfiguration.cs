using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LearningActivityConfiguration : IEntityTypeConfiguration<LearningActivity>
{
    private const int KindMaxLength = 32;
    private const string TableName = "LearningActivities";

    public void Configure(EntityTypeBuilder<LearningActivity> entity)
    {
        entity.HasIndex(x => x.OccurredAtUtc).IncludeProperties(x => new { x.TargetLanguage, x.UserId, x.Kind });
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(KindMaxLength).IsRequired();
        entity.Property(x => x.Timezone).HasMaxLength(ContentLimits.TimezoneMaxLength).IsRequired();
        entity.Property(x => x.EventId).HasMaxLength(ContentLimits.EventIdMaxLength).IsRequired();

        entity.Property(x => x.PayloadHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength);
        entity.HasIndex(x => new { x.UserId, x.EventId }).IsUnique();
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.LocalDate });

        entity.HasOne<Lesson>()
            .WithMany()
            .HasForeignKey(x => x.LessonId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
