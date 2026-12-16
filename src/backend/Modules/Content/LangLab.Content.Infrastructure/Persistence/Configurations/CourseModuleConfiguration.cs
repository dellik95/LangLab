using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class CourseModuleConfiguration : IEntityTypeConfiguration<CourseModule>
{
    private const int StatusMaxLength = 32;
    private const string TableName = "Modules";

    public void Configure(EntityTypeBuilder<CourseModule> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
        entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasIndex(x => new { x.CourseId, x.Position }).IsUnique();

        entity.HasMany(x => x.Lessons)
            .WithOne()
            .HasForeignKey(l => l.ModuleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
