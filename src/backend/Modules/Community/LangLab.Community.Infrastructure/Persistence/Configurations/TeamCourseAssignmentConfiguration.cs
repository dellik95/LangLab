using LangLab.Community.Domain.Teams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Community.Infrastructure.Persistence.Configurations;

internal sealed class TeamCourseAssignmentConfiguration : IEntityTypeConfiguration<TeamCourseAssignment>
{
    private const string TableName = "TeamCourseAssignments";

    public void Configure(EntityTypeBuilder<TeamCourseAssignment> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.DueAtUtc).IsConcurrencyToken();
        entity.HasIndex(x => new { x.TeamId, x.CourseId }).IsUnique();
    }
}
