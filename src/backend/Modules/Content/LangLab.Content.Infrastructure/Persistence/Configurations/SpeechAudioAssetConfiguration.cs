using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class SpeechAudioAssetConfiguration : IEntityTypeConfiguration<SpeechAudioAsset>
{
    private const int ContentHashMaxLength = 64;
    private const int VoiceMaxLength = 128;
    private const int NormalizedTextMaxLength = 500;
    private const int ContentTypeMaxLength = 64;
    private const int ProviderMaxLength = 64;
    private const string TableName = "SpeechAudioAssets";

    public void Configure(EntityTypeBuilder<SpeechAudioAsset> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ContentHash).HasMaxLength(ContentHashMaxLength).IsRequired();
        entity.Property(x => x.Language).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Voice).HasMaxLength(VoiceMaxLength).IsRequired();
        entity.Property(x => x.NormalizedText).HasMaxLength(NormalizedTextMaxLength).IsRequired();
        entity.Property(x => x.ContentType).HasMaxLength(ContentTypeMaxLength).IsRequired();
        entity.Property(x => x.AudioData).IsRequired();
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength).IsRequired();

        entity.HasIndex(x => x.ContentHash).IsUnique();
    }
}
