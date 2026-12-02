using System.Text.Json;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Register;

public sealed record RegisterUserRequest(
    string Email,
    string Password,
    string DisplayName,
    string? UiLocale,
    string AcceptedPrivacyVersion,
    string AcceptedTermsVersion,
    bool ConfirmedMinimumAge);

public sealed record RegisterAcceptedResponse(string Status, string Message);

public sealed record ActivationEmailOutboxPayload(
    Guid UserId,
    string Email,
    string DisplayName,
    string UiLocale,
    string RawToken,
    DateTimeOffset ExpiresAtUtc);

public sealed class RegistrationPolicy
{
    public const string SectionName = "Registration";
    public bool RequireEmailVerification { get; init; } = true;
}

public interface IRegistrationRepository
{
    Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<bool> TryPersistNewUserAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> TryPersistNewUserWithOutboxAsync(
        User user,
        SecurityToken verificationToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default);
}

public sealed class RegisterUserRequestValidator : AbstractValidator<RegisterUserRequest>
{
    public RegisterUserRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Email format is invalid.")
            .MaximumLength(ValidationLimits.EmailMaxLength);

        RuleFor(x => x.DisplayName)
            .NotEmpty().WithMessage("Display name is required.")
            .MaximumLength(ValidationLimits.DisplayNameMaxLength);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(ValidationLimits.PasswordMinLength)
                .WithMessage($"Password must be at least {ValidationLimits.PasswordMinLength} characters long.")
            .MaximumLength(ValidationLimits.PasswordMaxLength)
            .Matches("[A-Za-z]").WithMessage("Password must contain at least one letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");

        RuleFor(x => x.AcceptedPrivacyVersion)
            .Equal(LegalDocumentVersions.CurrentPrivacyVersion)
            .WithMessage($"Current Privacy Policy version ({LegalDocumentVersions.CurrentPrivacyVersion}) must be accepted.");

        RuleFor(x => x.AcceptedTermsVersion)
            .Equal(LegalDocumentVersions.CurrentTermsVersion)
            .WithMessage($"Current Terms of Use version ({LegalDocumentVersions.CurrentTermsVersion}) must be accepted.");

        RuleFor(x => x.ConfirmedMinimumAge)
            .Equal(true)
            .WithMessage($"You must confirm you are at least {LegalDocumentVersions.MinimumConsentAgeEu} years old.");
    }
}

public sealed class RegisterUserHandler(
    IValidator<RegisterUserRequest> validator,
    IRegistrationRepository repository,
    IPasswordHasherService passwordHasher,
    ICryptoTokenService cryptoTokenService,
    IClock clock,
    RegistrationPolicy? policy = null)
{
    public const string AcceptedStatus = "Accepted";
    public const string ActivatedStatus = "Active";
    public const string NeutralAcceptedMessage =
        "If this email can be registered, an activation message has been queued.";
    public const string ImmediateActivationMessage =
        "Your account is active and ready. You can sign in now.";

    private readonly RegistrationPolicy _policy = policy ?? new RegistrationPolicy();

    public async Task<Outcome<RegisterAcceptedResponse>> HandleAsync(
        RegisterUserRequest request,
        string clientIpAddress,
        CancellationToken cancellationToken = default)
    {
        var validationFailure = await validator.ValidateToFailureAsync(request, cancellationToken);
        if (validationFailure is not null)
        {
            return (DomainFailure)validationFailure;
        }

        return Email.Create(request.Email) switch
        {
            DomainFailure failure => failure,
            Email email => await RegisterValidatedAsync(request, email, clientIpAddress, cancellationToken)
        };
    }

    private async Task<Outcome<RegisterAcceptedResponse>> RegisterValidatedAsync(
        RegisterUserRequest request,
        Email email,
        string clientIpAddress,
        CancellationToken cancellationToken)
    {
        var exists = await repository.ExistsByNormalizedEmailAsync(email.Normalized, cancellationToken);
        if (exists)
        {
            return _policy.RequireEmailVerification
                ? new RegisterAcceptedResponse(AcceptedStatus, NeutralAcceptedMessage)
                : new RegisterAcceptedResponse(ActivatedStatus, ImmediateActivationMessage);
        }

        var nowUtc = clock.UtcNow;
        var uiLocale = string.Equals(request.UiLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase)
            ? DefaultLocales.English
            : DefaultLocales.Ukrainian;

        var passwordHash = passwordHasher.HashPassword(request.Password);
        var user = User.Register(email, passwordHash, request.DisplayName.Trim(), uiLocale, DefaultLocales.Spanish);
        user.AssignRole(IdentityRoleIds.Student);

        var ipHash = cryptoTokenService.ComputeSha256Hex(string.IsNullOrWhiteSpace(clientIpAddress) ? "unknown" : clientIpAddress);
        user.RecordConsent(ConsentDocumentType.Privacy, request.AcceptedPrivacyVersion, nowUtc, ipHash);
        user.RecordConsent(ConsentDocumentType.Terms, request.AcceptedTermsVersion, nowUtc, ipHash);

        if (!_policy.RequireEmailVerification)
        {
            user.ConfirmEmail(nowUtc);
            _ = await repository.TryPersistNewUserAsync(user, cancellationToken);
            return new RegisterAcceptedResponse(ActivatedStatus, ImmediateActivationMessage);
        }

        var rawToken = cryptoTokenService.GenerateOpaqueToken();
        var tokenHash = cryptoTokenService.ComputeSha256Hex(rawToken);
        var expiresAtUtc = nowUtc.AddHours(IdentityApplicationConstants.VerificationTokenExpiryHours);

        var verificationToken = SecurityToken.Create(
            user.Id,
            SecurityTokenPurpose.VerifyEmail,
            tokenHash,
            expiresAtUtc);

        var outboxPayload = JsonSerializer.Serialize(new ActivationEmailOutboxPayload(
            user.Id,
            user.Email,
            request.DisplayName.Trim(),
            uiLocale,
            rawToken,
            expiresAtUtc));

        var dedupeKey = $"activation:{user.Id}:{verificationToken.Id}";

        // Atomic write: user + role + consents + security token + outbox message in one SaveChangesAsync
        // If a concurrent request inserted the same normalized email first, returns false and we stay neutral (202).
        _ = await repository.TryPersistNewUserWithOutboxAsync(
            user,
            verificationToken,
            OutboxMessageTypes.ActivationEmail,
            outboxPayload,
            dedupeKey,
            nowUtc,
            cancellationToken);

        return new RegisterAcceptedResponse(AcceptedStatus, NeutralAcceptedMessage);
    }
}
