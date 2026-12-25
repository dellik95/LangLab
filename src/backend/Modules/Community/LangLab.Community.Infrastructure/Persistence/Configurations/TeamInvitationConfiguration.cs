using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Community.Domain.Teams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Community.Infrastructure.Persistence.Configurations;

internal sealed class TeamInvitationConfiguration : IEntityTypeConfiguration<TeamInvitation>
{
    private const int EmailMaxLength = 256;
    private const int TokenHashMaxLength = 128;
    private const string TableName = "TeamInvitations";

    public void Configure(EntityTypeBuilder<TeamInvitation> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Email).HasMaxLength(EmailMaxLength).IsRequired();
        entity.Property(x => x.TokenHash).HasMaxLength(TokenHashMaxLength).IsRequired();
        entity.Property(x => x.AcceptedAtUtc).IsConcurrencyToken();
        entity.Property(x => x.RevokedAtUtc).IsConcurrencyToken();
        entity.HasIndex(x => x.TokenHash).IsUnique();
        entity.HasIndex(x => x.TeamId);
    }
}
