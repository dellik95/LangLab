using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using EmailAddress = LangLab.BuildingBlocks.Domain.ValueObjects.Email;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Bootstrap;

public enum BootstrapAdminStatus
{
    Created = 0,
    SkippedAlreadyExists = 1
}

public sealed record BootstrapAdminInput(string Email, string Password, string DisplayName);

public sealed class BootstrapAdminService(
    IdentityDbContext dbContext,
    IPasswordHasherService passwordHasher,
    IClock clock)
{
    private const string BootstrapTraceId = "bootstrap-cli";

    public async Task<Outcome<BootstrapAdminStatus>> EnsureFirstAdminAsync(
        BootstrapAdminInput input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length < ValidationLimits.PasswordMinLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Password,
                $"Bootstrap administrator password must be at least {ValidationLimits.PasswordMinLength} characters.");
        }

        if (EmailAddress.Create(input.Email) is DomainFailure emailFailure)
        {
            return emailFailure;
        }

        var email = EmailAddress.FromTrusted(input.Email.Trim().ToLowerInvariant());

        var anyAdminExists = await dbContext.RoleAssignments
            .AsNoTracking()
            .AnyAsync(ra => ra.RoleId == IdentityRoleIds.Administrator, cancellationToken);

        if (anyAdminExists)
        {
            return BootstrapAdminStatus.SkippedAlreadyExists;
        }

        var emailExists = await dbContext.Users
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == email.Normalized, cancellationToken);

        if (emailExists)
        {
            return BootstrapAdminStatus.SkippedAlreadyExists;
        }

        var nowUtc = clock.UtcNow;
        var displayName = string.IsNullOrWhiteSpace(input.DisplayName)
            ? IdentityRoleNames.AdministratorDisplayName
            : input.DisplayName.Trim();

        var admin = User.CreateBootstrappedAdmin(
            email,
            passwordHasher.HashPassword(input.Password),
            displayName,
            nowUtc);

        admin.AssignRole(IdentityRoleIds.Administrator);

        dbContext.Users.Add(admin);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            actorId: null,
            targetId: admin.Id,
            action: AuditAction.AdminBootstrapped,
            oldValueJson: null,
            newValueJson: $"{{\"email\":\"{admin.Email}\",\"role\":\"{IdentityRoleNames.AdministratorDisplayName}\"}}",
            traceId: BootstrapTraceId,
            createdAtUtc: nowUtc));

        await dbContext.SaveChangesAsync(cancellationToken);
        return BootstrapAdminStatus.Created;
    }
}
