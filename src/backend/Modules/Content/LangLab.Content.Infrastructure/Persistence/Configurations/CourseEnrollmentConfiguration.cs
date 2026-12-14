using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class CourseEnrollmentConfiguration : IEntityTypeConfiguration<CourseEnrollment>
{
    private const string TableName = "CourseEnrollments";

    public void Configure(EntityTypeBuilder<CourseEnrollment> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
        entity.HasOne<Course>()
            .WithMany()
            .HasForeignKey(x => x.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
