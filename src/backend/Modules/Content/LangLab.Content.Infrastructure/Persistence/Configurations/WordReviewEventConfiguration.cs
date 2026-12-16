using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class WordReviewEventConfiguration : IEntityTypeConfiguration<WordReviewEvent>
{
    private const int RatingMaxLength = 16;
    private const int StateMaxLength = 24;
    private const string TableName = "WordReviewEvents";

    public void Configure(EntityTypeBuilder<WordReviewEvent> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.NextState).HasConversion<string>().HasMaxLength(StateMaxLength);
        entity.Property(x => x.RequestId).HasMaxLength(ExerciseLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.Rating).HasConversion<string>().HasMaxLength(RatingMaxLength).IsRequired();
        entity.Property(x => x.AlgorithmVersion).HasMaxLength(VocabularyLimits.AlgorithmVersionMaxLength).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
        entity.HasIndex(x => new { x.UserWordId, x.ReviewedAtUtc });

        entity.HasOne<UserWord>()
            .WithMany()
            .HasForeignKey(x => x.UserWordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
