using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class VocabularyDeckConfiguration : IEntityTypeConfiguration<VocabularyDeck>
{
    public void Configure(EntityTypeBuilder<VocabularyDeck> entity)
    {
        entity.ToTable("VocabularyDecks");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.Title).HasMaxLength(VocabularyLimits.DeckTitleMaxLength).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(VocabularyLimits.DeckDescriptionMaxLength).IsRequired();
        entity.Property(x => x.Icon).HasMaxLength(VocabularyLimits.DeckIconMaxLength).IsRequired();
        entity.Property(x => x.Color).HasMaxLength(VocabularyLimits.DeckColorMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.IsPinned, x.UpdatedAtUtc });

        entity.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(i => i.DeckId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class VocabularyDeckItemConfiguration : IEntityTypeConfiguration<VocabularyDeckItem>
{
    public void Configure(EntityTypeBuilder<VocabularyDeckItem> entity)
    {
        entity.ToTable("VocabularyDeckItems");
        entity.HasKey(x => new { x.DeckId, x.UserWordId });
        entity.HasIndex(x => x.UserWordId);

        entity.HasOne<UserWord>()
            .WithMany(w => w.DeckLinks)
            .HasForeignKey(x => x.UserWordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
