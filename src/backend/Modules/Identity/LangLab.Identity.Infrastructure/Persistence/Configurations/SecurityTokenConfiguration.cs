using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class SecurityTokenConfiguration : IEntityTypeConfiguration<SecurityToken>
{
    private const int PurposeMaxLength = 32;
    private const string TableName = "SecurityTokens";

    public void Configure(EntityTypeBuilder<SecurityToken> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(PurposeMaxLength).IsRequired();
        entity.Property(x => x.TokenHash).HasMaxLength(IdentityLimits.TokenHashMaxLength).IsRequired();
        entity.Property(x => x.RowVersion).IsRowVersion();
        entity.HasIndex(x => x.TokenHash).IsUnique();
        entity.HasIndex(x => new { x.UserId, x.Purpose, x.ConsumedAtUtc });
    }
}
