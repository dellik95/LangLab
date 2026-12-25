using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Knowledge.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Knowledge.Infrastructure.Persistence.Configurations;

internal sealed class KnowledgeChunkConfiguration : IEntityTypeConfiguration<KnowledgeChunk>
{
    private const int VisibilityMaxLength = 24;
    private static readonly int TitleMaxLength = 2 * ValidationLimits.TitleMaxLength + ": ".Length;
    private const int EmbeddingModelMaxLength = 64;
    private const string TableName = "KnowledgeChunks";

    public void Configure(EntityTypeBuilder<KnowledgeChunk> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.Visibility).HasMaxLength(VisibilityMaxLength).IsRequired();
        entity.Property(x => x.Title).HasMaxLength(TitleMaxLength).IsRequired();
        entity.Property(x => x.ContentText).IsRequired();
        entity.Property(x => x.TextHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsRequired();
        entity.Property(x => x.EmbeddingModel).HasMaxLength(EmbeddingModelMaxLength).IsRequired();
        entity.Property(x => x.TokensJson).IsRequired();

        entity.HasIndex(x => new { x.TargetLanguage, x.IsActive, x.Visibility });
        entity.HasIndex(x => new { x.LessonId, x.IsActive });
        entity.HasIndex(x => x.TextHash);
        entity.HasIndex(x => new { x.LessonId, x.ActivePosition }).IsUnique()
            .HasFilter("[ActivePosition] IS NOT NULL");
        entity.Property(x => x.IsActive).IsConcurrencyToken();
        entity.Property(x => x.VectorSynced).HasDefaultValue(false);
        entity.HasIndex(x => new { x.LessonId, x.Id }).HasFilter("[VectorSynced] = 0");
    }
}
