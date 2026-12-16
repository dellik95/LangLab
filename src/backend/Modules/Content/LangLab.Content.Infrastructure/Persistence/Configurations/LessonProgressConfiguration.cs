using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LessonProgressConfiguration : IEntityTypeConfiguration<LessonProgress>
{
    private const string TableName = "LessonProgresses";

    public void Configure(EntityTypeBuilder<LessonProgress> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.HasKey(x => x.Id);
        entity.Property(x => x.LastSectionId).HasMaxLength(ContentLimits.LastSectionIdMaxLength);
        entity.Property(x => x.StateJson).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
        entity.HasIndex(x => x.UserId);

        entity.HasOne<Lesson>()
            .WithMany()
            .HasForeignKey(x => x.LessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
