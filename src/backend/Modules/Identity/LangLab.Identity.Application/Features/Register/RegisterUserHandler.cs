using System.Text.Json;
using FluentValidation;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Validation;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Register;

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

        var dedupeKey = $"{OutboxMessageTypes.ActivationPrefix(user.Id)}{verificationToken.Id}";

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
