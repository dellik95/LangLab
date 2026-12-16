using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class MfaLoginChallengeConfiguration : IEntityTypeConfiguration<MfaLoginChallenge>
{
    private const int ChallengeTokenHashMaxLength = 128;
    private const string TableName = "MfaLoginChallenges";

    public void Configure(EntityTypeBuilder<MfaLoginChallenge> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ChallengeTokenHash).HasMaxLength(ChallengeTokenHashMaxLength).IsRequired();
        entity.HasIndex(x => x.ChallengeTokenHash).IsUnique();
    }
}
