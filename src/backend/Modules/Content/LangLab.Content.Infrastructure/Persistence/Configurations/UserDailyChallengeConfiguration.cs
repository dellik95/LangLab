using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class UserDailyChallengeConfiguration : IEntityTypeConfiguration<UserDailyChallenge>
{
    private const string TableName = "UserDailyChallenges";

    public void Configure(EntityTypeBuilder<UserDailyChallenge> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.ChallengeId, x.LocalDate }).IsUnique();
        entity.HasOne<DailyChallenge>()
            .WithMany()
            .HasForeignKey(x => x.ChallengeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
