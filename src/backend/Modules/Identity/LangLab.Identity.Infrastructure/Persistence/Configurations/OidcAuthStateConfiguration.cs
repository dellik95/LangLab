using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class OidcAuthStateConfiguration : IEntityTypeConfiguration<OidcAuthState>
{
    private const int StateMaxLength = 128;
    private const int NonceMaxLength = 128;
    private const int ProviderMaxLength = 32;
    private const int FlowKindMaxLength = 16;
    private const string TableName = "OidcAuthStates";

    public void Configure(EntityTypeBuilder<OidcAuthState> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.State).HasMaxLength(StateMaxLength).IsRequired();
        entity.Property(x => x.Nonce).HasMaxLength(NonceMaxLength).IsRequired();
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength).IsRequired();
        entity.Property(x => x.FlowKind).HasMaxLength(FlowKindMaxLength).IsRequired();
        entity.HasIndex(x => x.State).IsUnique();
    }
}
