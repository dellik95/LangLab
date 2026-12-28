using LangLab.Community.Domain.Constants;
using LangLab.Community.Domain.Leaderboards;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Community.Infrastructure.Persistence.Configurations;

internal sealed class LeaderboardOptInConfiguration : IEntityTypeConfiguration<LeaderboardOptIn>
{
    private const int PublicAliasMaxLength = 60;
    private const string TableName = "LeaderboardOptIns";

    public void Configure(EntityTypeBuilder<LeaderboardOptIn> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(CommunitySchema.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.PublicAlias).HasMaxLength(PublicAliasMaxLength).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage }).IsUnique();
    }
}
