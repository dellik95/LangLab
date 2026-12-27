using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentIssueReportConfiguration : IEntityTypeConfiguration<ContentIssueReport>
{
    private const int CategoryMaxLength = 64;
    private const int DescriptionMaxLength = 4000;
    private const int StatusMaxLength = 24;
    private const int ResolutionNoteMaxLength = 1000;
    private const string TableName = "ContentIssueReports";

    public void Configure(EntityTypeBuilder<ContentIssueReport> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(CategoryMaxLength).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(DescriptionMaxLength).IsRequired();
        entity.Property(x => x.AttachmentsJson).HasDefaultValue("[]").IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.ResolutionNote).HasMaxLength(ResolutionNoteMaxLength);

        entity.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        entity.HasIndex(x => x.LessonId);
    }
}
