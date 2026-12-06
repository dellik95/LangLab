using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RoleAssignment> RoleAssignments => Set<RoleAssignment>();
    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();
    public DbSet<SecurityToken> SecurityTokens => Set<SecurityToken>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<UserLanguageProfile> UserLanguageProfiles => Set<UserLanguageProfile>();
    public DbSet<UserConsent> UserConsents => Set<UserConsent>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<DataRequest> DataRequests => Set<DataRequest>();
    public DbSet<ReminderPreference> ReminderPreferences => Set<ReminderPreference>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<ReminderDelivery> ReminderDeliveries => Set<ReminderDelivery>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(IdentitySchema.Name);

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(ValidationLimits.EmailMaxLength).IsRequired();
            entity.Property(x => x.NormalizedEmail).HasMaxLength(ValidationLimits.EmailMaxLength).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(IdentityLimits.PasswordHashMaxLength).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.PlanCode).HasMaxLength(32).IsRequired().HasDefaultValue(PlanCodes.Free);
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
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(IdentityLimits.RoleCodeMaxLength).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(IdentityLimits.RoleNameMaxLength).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();

            entity.HasData(
                Role.Create(IdentityRoleIds.Student, IdentityRoles.Student, IdentityRoleNames.StudentDisplayName),
                Role.Create(IdentityRoleIds.Administrator, IdentityRoles.Administrator, IdentityRoleNames.AdministratorDisplayName),
                Role.Create(IdentityRoleIds.Editor, IdentityRoles.Editor, IdentityRoleNames.EditorDisplayName),
                Role.Create(IdentityRoleIds.Reviewer, IdentityRoles.Reviewer, IdentityRoleNames.ReviewerDisplayName),
                Role.Create(IdentityRoleIds.Publisher, IdentityRoles.Publisher, IdentityRoleNames.PublisherDisplayName),
                Role.Create(IdentityRoleIds.Support, IdentityRoles.Support, IdentityRoleNames.SupportDisplayName));
        });

        modelBuilder.Entity<RoleAssignment>(entity =>
        {
            entity.ToTable("RoleAssignments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.ScopeId).HasMaxLength(IdentityLimits.ScopeIdMaxLength);
            entity.Property(x => x.RowVersion).IsRowVersion();

            entity.HasOne(x => x.Role)
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.UserId, x.RoleId, x.ScopeType, x.ScopeId }).IsUnique();
        });

        modelBuilder.Entity<RefreshSession>(entity =>
        {
            entity.ToTable("RefreshSessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(IdentityLimits.TokenHashMaxLength).IsRequired();
            entity.Property(x => x.DeviceInfo).HasMaxLength(IdentityLimits.DeviceInfoMaxLength).IsRequired();
            entity.Property(x => x.DeviceSummary).HasMaxLength(160).HasDefaultValue("Web browser").IsRequired();
            entity.Property(x => x.MaskedIp).HasMaxLength(64);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.RevokedAtUtc });
            entity.HasIndex(x => x.FamilyId);
        });

        modelBuilder.Entity<SecurityToken>(entity =>
        {
            entity.ToTable("SecurityTokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.TokenHash).HasMaxLength(IdentityLimits.TokenHashMaxLength).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.Purpose, x.ConsumedAtUtc });
        });

        modelBuilder.Entity<UserProfile>(entity =>
        {
            entity.ToTable("UserProfiles");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.DisplayName).HasMaxLength(ValidationLimits.DisplayNameMaxLength).IsRequired();
            entity.Property(x => x.UiLocale).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.NativeLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(IdentityLimits.TimezoneMaxLength).IsRequired();
            entity.Property(x => x.Theme).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.ActiveTargetLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
        });

        modelBuilder.Entity<UserLanguageProfile>(entity =>
        {
            entity.ToTable("UserLanguageProfiles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetLanguage)
                .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
                .HasMaxLength(ValidationLimits.LanguageCodeMaxLength)
                .IsRequired();
            entity.Property(x => x.LevelScale).HasMaxLength(ValidationLimits.LevelScaleMaxLength).IsRequired();
            entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength);
            entity.Property(x => x.OnboardingStep).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.GoalsJson).IsRequired();
            entity.Property(x => x.InterestsJson).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => new { x.UserId, x.TargetLanguage }).IsUnique();
        });

        modelBuilder.Entity<UserConsent>(entity =>
        {
            entity.ToTable("UserConsents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.DocumentVersion).HasMaxLength(IdentityLimits.DocumentVersionMaxLength).IsRequired();
            entity.Property(x => x.IpHash).HasMaxLength(IdentityLimits.IpHashMaxLength).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.DocumentType, x.AcceptedAtUtc });
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.ToTable("AuditEntries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasConversion<string>().HasMaxLength(64).IsRequired();
            entity.Property(x => x.TraceId).HasMaxLength(IdentityLimits.TraceIdMaxLength).IsRequired();
            entity.HasIndex(x => x.CreatedAtUtc);
            entity.HasIndex(x => x.TargetId);
        });

        modelBuilder.Entity<DataRequest>(entity =>
        {
            entity.ToTable("DataRequests");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.DownloadToken).HasMaxLength(128);
            entity.HasIndex(x => new { x.OwnerId, x.CreatedAtUtc });
            entity.HasIndex(x => x.ExpiresAtUtc);
        });

        modelBuilder.Entity<ReminderPreference>(entity =>
        {
            entity.ToTable("ReminderPreferences");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PreferredLocalTime).HasMaxLength(8).IsRequired();
            entity.Property(x => x.Timezone).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DaysOfWeekCsv).HasMaxLength(64).IsRequired();
            entity.Property(x => x.QuietHoursStart).HasMaxLength(8).IsRequired();
            entity.Property(x => x.QuietHoursEnd).HasMaxLength(8).IsRequired();
            entity.Property(x => x.UnsubscribeToken).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.UserId).IsUnique();
            entity.HasIndex(x => x.UnsubscribeToken).IsUnique();
        });

        modelBuilder.Entity<PushSubscription>(entity =>
        {
            entity.ToTable("PushSubscriptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Endpoint).HasMaxLength(1024).IsRequired();
            entity.Property(x => x.P256dh).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Auth).HasMaxLength(128).IsRequired();
            entity.Property(x => x.UserAgent).HasMaxLength(256);
            entity.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<ReminderDelivery>(entity =>
        {
            entity.ToTable("ReminderDeliveries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ReminderType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.TargetLanguage).HasMaxLength(16).IsRequired();
            entity.Property(x => x.LocalDate).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Channel).HasMaxLength(16).IsRequired();
            entity.HasIndex(x => new { x.UserId, x.ReminderType, x.TargetLanguage, x.LocalDate }).IsUnique();
        });

        modelBuilder.ConfigureOutboxTables(IdentitySchema.Name);
    }
}

public sealed class IdentityDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<IdentityDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("LANGLAB_CONNECTION_STRING")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(IdentitySchema.MigrationsHistoryTable, IdentitySchema.Name));

        return new IdentityDbContext(optionsBuilder.Options);
    }
}
