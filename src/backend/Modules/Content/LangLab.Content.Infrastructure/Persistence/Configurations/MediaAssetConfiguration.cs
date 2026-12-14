using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class MediaAssetConfiguration : IEntityTypeConfiguration<MediaAsset>
{
    private const int StorageKeyMaxLength = 512;
    private const int PublicUrlMaxLength = 512;
    private const int FileNameMaxLength = 256;
    private const int MimeTypeMaxLength = 128;
    private const int Sha256MaxLength = 64;
    private const int KindMaxLength = 24;
    private const int AltTextMaxLength = 500;
    private const int ScanStatusMaxLength = 24;
    private const string TableName = "MediaAssets";

    public void Configure(EntityTypeBuilder<MediaAsset> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.ImageBase64).IsUnicode(false);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.StorageKey).HasMaxLength(StorageKeyMaxLength).IsRequired();
        entity.Property(x => x.PublicUrl).HasMaxLength(PublicUrlMaxLength).IsRequired();
        entity.Property(x => x.FileName).HasMaxLength(FileNameMaxLength).IsRequired();
        entity.Property(x => x.MimeType).HasMaxLength(MimeTypeMaxLength).IsRequired();
        entity.Property(x => x.Sha256).HasMaxLength(Sha256MaxLength).IsRequired();
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(KindMaxLength).IsRequired();
        entity.Property(x => x.AltText).HasMaxLength(AltTextMaxLength);
        entity.Property(x => x.Language).HasMaxLength(ContentLimits.LanguageCodeMaxLength);
        entity.Property(x => x.ScanStatus).HasConversion<string>().HasMaxLength(ScanStatusMaxLength).IsRequired();

        entity.HasIndex(x => x.Sha256);
        entity.HasIndex(x => new { x.Kind, x.CreatedAtUtc });
    }
}
