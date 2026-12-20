using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ExerciseSessionConfiguration : IEntityTypeConfiguration<ExerciseSession>
{
    private const int StatusMaxLength = 24;
    private const string TableName = "ExerciseSessions";

    public void Configure(EntityTypeBuilder<ExerciseSession> entity)
    {
        entity.HasIndex(x => new { x.Status, x.CompletedAtUtc }).IncludeProperties(x => new { x.TargetLanguage, x.ScorePercent });
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property<byte[]>("RowVersion").IsRowVersion();
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.CourseSlug).HasMaxLength(ValidationLimits.SlugMaxLength);
        entity.Property(x => x.Mode).HasMaxLength(ExerciseLimits.ModeMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.Status, x.LastActivityAtUtc });

        entity.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(i => i.SessionId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.Attempts)
            .WithOne()
            .HasForeignKey(a => a.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
