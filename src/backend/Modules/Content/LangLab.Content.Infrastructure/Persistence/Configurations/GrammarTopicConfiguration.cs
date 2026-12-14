using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class GrammarTopicConfiguration : IEntityTypeConfiguration<GrammarTopic>
{
    private const int SlugMaxLength = 128;
    private const int TitleUkMaxLength = 200;
    private const int TitleEnMaxLength = 200;
    private const int CategoryMaxLength = 48;
    private const int SummaryUkMaxLength = 500;
    private const int SummaryEnMaxLength = 500;
    private const int FormulaMaxLength = 400;
    private const int StatusMaxLength = 32;
    private const string TableName = "GrammarTopics";

    public void Configure(EntityTypeBuilder<GrammarTopic> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.Slug).HasMaxLength(SlugMaxLength).IsRequired();
        entity.Property(x => x.TitleUk).HasMaxLength(TitleUkMaxLength).IsRequired();
        entity.Property(x => x.TitleEn).HasMaxLength(TitleEnMaxLength).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(CategoryMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.SummaryUk).HasMaxLength(SummaryUkMaxLength).IsRequired();
        entity.Property(x => x.SummaryEn).HasMaxLength(SummaryEnMaxLength).IsRequired();
        entity.Property(x => x.ExplanationUk).IsRequired();
        entity.Property(x => x.ExplanationEn).IsRequired();
        entity.Property(x => x.Formula).HasMaxLength(FormulaMaxLength);
        entity.Property(x => x.RulesJson).IsRequired();
        entity.Property(x => x.CommonMistakesJson).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();

        entity.HasIndex(x => new { x.TargetLanguage, x.Slug }).IsUnique();
        entity.HasIndex(x => new { x.TargetLanguage, x.Status, x.LevelCode, x.Category });

        entity.HasMany(x => x.Examples)
            .WithOne()
            .HasForeignKey(e => e.GrammarTopicId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.ExerciseLinks)
            .WithOne()
            .HasForeignKey(l => l.GrammarTopicId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
