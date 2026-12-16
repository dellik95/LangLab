using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentImportJobConfiguration : IEntityTypeConfiguration<ContentImportJob>
{
    private const int KindMaxLength = 64;
    private const int AdapterNameMaxLength = 64;
    private const int StatusMaxLength = 24;
    private const string TableName = "ContentImportJobs";

    public void Configure(EntityTypeBuilder<ContentImportJob> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Kind).HasMaxLength(KindMaxLength).IsRequired();
        entity.Property(x => x.AdapterName).HasMaxLength(AdapterNameMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.SummaryReportJson).IsRequired();

        entity.HasIndex(x => x.CreatedAtUtc);
    }
}
