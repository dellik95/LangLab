using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Security;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Sessions;

public sealed record LoginRequest(string Email, string Password, bool RememberMe = false);

public sealed record AuthenticatedUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    string UiLocale,
    string ActiveTargetLanguage,
    bool OnboardingCompleted,
    string PlanCode = PlanCodes.Free,
    IReadOnlyDictionary<string, bool>? Entitlements = null,
    IReadOnlyList<ScopedRoleAssignmentDto>? ScopedRoles = null);

public sealed record AuthTokenPair(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RawRefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    AuthenticatedUserDto User,
    bool MfaRequired = false,
    string? MfaChallengeToken = null);

public sealed record AuthSessionResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    AuthenticatedUserDto User,
    bool MfaRequired = false,
    string? MfaChallengeToken = null);

public sealed record IssuedAccessToken(string Token, DateTimeOffset ExpiresAtUtc);

public interface IJwtTokenService
{
    IssuedAccessToken IssueAccessToken(User user, IReadOnlyList<string> roles, Guid? sessionFamilyId = null);
}

public interface ISessionRepository
{
    Task<User?> FindUserWithAuthDataByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<User?> FindUserWithAuthDataByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<RefreshSession?> FindRefreshSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<RefreshSession?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RefreshSession>> FindSessionsByFamilyIdAsync(Guid familyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RefreshSession>> FindActiveSessionsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddRefreshSessionAsync(RefreshSession session, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email format is invalid.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.");
    }
}

public sealed class LoginHandler(
    IValidator<LoginRequest> validator,
    ISessionRepository repository,
    IPasswordHasherService passwordHasher,
    ICryptoTokenService cryptoTokenService,
    IJwtTokenService jwtTokenService,
    IClock clock,
    IMfaChallengeIssuer? mfaChallengeIssuer = null)
{
    private const string NeutralLoginError = "Invalid email or password, or account is not active.";

    public async Task<Outcome<AuthTokenPair>> HandleAsync(
        LoginRequest request,
        string deviceInfo,
        CancellationToken cancellationToken = default,
        string? rawIp = null)
    {
        var validationFailure = await validator.ValidateToFailureAsync(request, cancellationToken);
        if (validationFailure is not null)
        {
            return (DomainFailure)validationFailure;
        }

        if (Email.Create(request.Email) is DomainFailure emailFailure)
        {
            return emailFailure;
        }

        var email = Email.FromTrusted(request.Email.Trim().ToLowerInvariant());
        var user = await repository.FindUserWithAuthDataByEmailAsync(email.Normalized, cancellationToken);
        var nowUtc = clock.UtcNow;

        if (user is null)
        {
            return (DomainFailure)new UnauthorizedFailure(IdentityErrorCodes.InvalidCredentials, NeutralLoginError);
        }

        if (user.IsLockedOut(nowUtc))
        {
            var retrySeconds = Math.Max(1, (int)Math.Ceiling((user.LockoutEndUtc!.Value - nowUtc).TotalSeconds));
            return (DomainFailure)new TooManyRequestsFailure(
                IdentityErrorCodes.AccountLockedOut,
                "Too many failed sign-in attempts. Please wait and try again.",
                retrySeconds);
        }

        if (!passwordHasher.VerifyPassword(user.PasswordHash, request.Password))
        {
            user.RecordFailedLogin(nowUtc);
            await repository.SaveChangesAsync(cancellationToken);
            return (DomainFailure)new UnauthorizedFailure(IdentityErrorCodes.InvalidCredentials, NeutralLoginError);
        }

        if (user.Status != UserStatus.Active || !user.EmailConfirmedAtUtc.HasValue)
        {
            return (DomainFailure)new UnauthorizedFailure(IdentityErrorCodes.InvalidCredentials, NeutralLoginError);
        }

        user.ResetFailedLogins();

        var roles = ExtractRoles(user);
        if (mfaChallengeIssuer is not null)
        {
            var mfaToken = await mfaChallengeIssuer.TryCreateChallengeIfMfaEnabledAsync(user.Id, request.RememberMe, cancellationToken);
            if (!string.IsNullOrEmpty(mfaToken))
            {
                await repository.SaveChangesAsync(cancellationToken);
                return new AuthTokenPair(
                    string.Empty,
                    nowUtc,
                    string.Empty,
                    nowUtc,
                    BuildUserDto(user, roles),
                    MfaRequired: true,
                    MfaChallengeToken: mfaToken);
            }
        }
        var familyId = Guid.CreateVersion7();
        var accessToken = jwtTokenService.IssueAccessToken(user, roles, familyId);
        var rawRefreshToken = cryptoTokenService.GenerateOpaqueToken();
        var refreshHash = cryptoTokenService.ComputeSha256Hex(rawRefreshToken);
        var refreshDays = request.RememberMe
            ? IdentityApplicationConstants.RefreshTokenDefaultDays * 2
            : IdentityApplicationConstants.RefreshTokenDefaultDays;
        var refreshExpiresAtUtc = nowUtc.AddDays(refreshDays);

        var session = RefreshSession.Create(
            user.Id,
            familyId,
            refreshHash,
            refreshExpiresAtUtc,
            string.IsNullOrWhiteSpace(deviceInfo) ? "unknown" : deviceInfo,
            nowUtc,
            rawIp);

        await repository.AddRefreshSessionAsync(session, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new AuthTokenPair(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            rawRefreshToken,
            refreshExpiresAtUtc,
            BuildUserDto(user, roles));
    }

    public static IReadOnlyList<string> ExtractRoles(User user) =>
        user.RoleAssignments
            .Where(ra => ra.Role is not null)
            .Select(ra => ra.Role!.Code)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static AuthenticatedUserDto BuildUserDto(User user, IReadOnlyList<string> roles)
    {
        var activeLang = user.Profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish;
        var langProfile = user.LanguageProfiles.FirstOrDefault(lp =>
            string.Equals(lp.TargetLanguage.Value, activeLang, StringComparison.OrdinalIgnoreCase));

        var isAdmin = roles.Any(r => string.Equals(r, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase));
        var normalizedPlan = PlanCodes.Normalize(user.PlanCode);
        var entitlements = PlanEntitlementMatrix.ResolveEntitlements(normalizedPlan, isAdmin);

        var scopedRoles = user.RoleAssignments
            .Where(ra => ra.Role is not null)
            .Select(ra => new ScopedRoleAssignmentDto(
                ra.Id,
                ra.Role!.Code,
                ra.Role.Name,
                ra.ScopeType.ToString(),
                ra.ScopeId,
                ra.CreatedAtUtc))
            .ToArray();

        return new AuthenticatedUserDto(
            user.Id,
            user.Email,
            user.Profile?.DisplayName ?? user.Email,
            roles,
            user.Profile?.UiLocale ?? DefaultLocales.Ukrainian,
            activeLang,
            langProfile?.CompletedAtUtc is not null,
            normalizedPlan,
            entitlements,
            scopedRoles);
    }
}

public sealed class GetCurrentUserHandler(ISessionRepository repository)
{
    public async Task<Outcome<AuthenticatedUserDto>> HandleAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithAuthDataByIdAsync(userId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            return (DomainFailure)new UnauthorizedFailure(IdentityErrorCodes.InvalidCredentials, "User session is no longer valid.");
        }

        var roles = LoginHandler.ExtractRoles(user);
        return LoginHandler.BuildUserDto(user, roles);
    }
}
