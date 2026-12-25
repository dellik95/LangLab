using LangLab.Community.Domain.Leaderboards;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Community.Infrastructure.Persistence.Configurations;

internal sealed class GroupChallengeConfiguration : IEntityTypeConfiguration<GroupChallenge>
{
    private const int TitleMaxLength = 120;
    private const int MetricMaxLength = 24;
    private const string TableName = "GroupChallenges";

    public void Configure(EntityTypeBuilder<GroupChallenge> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Title).HasMaxLength(TitleMaxLength).IsRequired();
        entity.Property(x => x.Metric).HasMaxLength(MetricMaxLength).IsRequired();
        entity.HasIndex(x => x.TeamId);
    }
}
