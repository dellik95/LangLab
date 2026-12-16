using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    private const int ProgramMaxLength = 80;
    private const int StatusMaxLength = 32;
    private const string TableName = "Courses";

    public void Configure(EntityTypeBuilder<Course> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Slug).HasMaxLength(ValidationLimits.SlugMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelScale).HasMaxLength(ValidationLimits.LevelScaleMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.Program).HasMaxLength(ProgramMaxLength);
        entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
        entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
        entity.Property(x => x.CoverUrl).HasMaxLength(ContentLimits.CoverUrlMaxLength);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasIndex(x => x.Slug).IsUnique();
        entity.HasIndex(x => new { x.TargetLanguage, x.Status, x.LevelCode });

        entity.HasOne<Language>()
            .WithMany()
            .HasForeignKey(x => x.TargetLanguage)
            .HasPrincipalKey(l => l.Code)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasMany(x => x.Modules)
            .WithOne()
            .HasForeignKey(m => m.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
