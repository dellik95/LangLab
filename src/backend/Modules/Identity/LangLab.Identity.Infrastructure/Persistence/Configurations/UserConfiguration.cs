using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    private const int StatusMaxLength = 32;
    private const int PlanCodeMaxLength = 32;
    private const int ManualPlanCodeMaxLength = 32;
    private const string TableName = "Users";

    public void Configure(EntityTypeBuilder<User> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Email).HasMaxLength(ValidationLimits.EmailMaxLength).IsRequired();
        entity.Property(x => x.NormalizedEmail).HasMaxLength(ValidationLimits.EmailMaxLength).IsRequired();
        entity.Property(x => x.PasswordHash).HasMaxLength(IdentityLimits.PasswordHashMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.PlanCode).HasMaxLength(PlanCodeMaxLength).IsRequired().HasDefaultValue(PlanCodes.Free);
        entity.Property(x => x.ManualPlanCode).HasMaxLength(ManualPlanCodeMaxLength).IsConcurrencyToken();
        entity.Property(x => x.ManualPlanUntilUtc).IsConcurrencyToken();
        entity.Property(x => x.BillingPlanRevision).HasDefaultValue(0L).IsConcurrencyToken();
        entity.Property(x => x.RowVersion).IsRowVersion();
        entity.HasIndex(x => x.NormalizedEmail).IsUnique();

        entity.HasOne(x => x.Profile)
            .WithOne()
            .HasForeignKey<UserProfile>(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.RoleAssignments)
            .WithOne()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.RefreshSessions)
            .WithOne()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.SecurityTokens)
            .WithOne()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.Consents)
            .WithOne()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.LanguageProfiles)
            .WithOne()
            .HasForeignKey(lp => lp.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
