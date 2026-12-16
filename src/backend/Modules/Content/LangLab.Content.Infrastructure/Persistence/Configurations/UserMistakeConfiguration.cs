using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class UserMistakeConfiguration : IEntityTypeConfiguration<UserMistake>
{
    private const int SourceTypeMaxLength = 32;
    private const string TableName = "UserMistakes";

    public void Configure(EntityTypeBuilder<UserMistake> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(SourceTypeMaxLength).IsRequired();
        entity.Property(x => x.PromptPreview).HasMaxLength(MistakeLimits.PromptPreviewMaxLength).IsRequired();
        entity.Property(x => x.ExpectedAnswer).HasMaxLength(MistakeLimits.AnswerPreviewMaxLength).IsRequired();
        entity.Property(x => x.LastSubmittedAnswer).HasMaxLength(MistakeLimits.AnswerPreviewMaxLength);

        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.SourceType, x.SourceId }).IsUnique();
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.MasteredAtUtc, x.LastMistakeAtUtc });
    }
}
