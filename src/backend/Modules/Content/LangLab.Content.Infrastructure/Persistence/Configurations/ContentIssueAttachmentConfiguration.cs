using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentIssueAttachmentConfiguration : IEntityTypeConfiguration<ContentIssueAttachment>
{
    public void Configure(EntityTypeBuilder<ContentIssueAttachment> builder)
    {
        builder.ToTable("ContentIssueAttachments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LessonId).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.MimeType).HasMaxLength(128).IsRequired();
        builder.Property(x => x.SizeBytes).IsRequired();
        builder.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ContentBytes).IsRequired();
        builder.Property(x => x.UploadedBy).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        builder.HasIndex(x => x.LessonId);
        builder.HasIndex(x => x.CreatedAtUtc);
    }
}
