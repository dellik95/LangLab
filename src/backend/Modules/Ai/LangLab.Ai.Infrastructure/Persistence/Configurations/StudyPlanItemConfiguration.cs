using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class StudyPlanItemConfiguration : IEntityTypeConfiguration<StudyPlanItem>
{
    private const int ActivityTypeMaxLength = 32;
    private const int TitleMaxLength = 200;
    private const int RoutePathMaxLength = 200;
    private const int ReasonMaxLength = 500;
    private const string TableName = "StudyPlanItems";

    public void Configure(EntityTypeBuilder<StudyPlanItem> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ActivityType).HasMaxLength(ActivityTypeMaxLength).IsRequired();
        entity.Property(x => x.Title).HasMaxLength(TitleMaxLength).IsRequired();
        entity.Property(x => x.RoutePath).HasMaxLength(RoutePathMaxLength).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(ReasonMaxLength).IsRequired();

        entity.HasIndex(x => new { x.StudyPlanId, x.DayIndex, x.Position }).IsUnique();
    }
}
