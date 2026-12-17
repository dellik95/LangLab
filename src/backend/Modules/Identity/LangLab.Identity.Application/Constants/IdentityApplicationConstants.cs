namespace LangLab.Identity.Application.Constants;

public static class IdentityApplicationConstants
{
    public const int VerificationTokenExpiryHours = 24;
    public const int PasswordResetTokenExpiryHours = 2;
    public const int AccessTokenDefaultMinutes = 15;
    public const int RefreshTokenDefaultDays = 14;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MinPageNumber = 1;
    public const int MaxOutboxBatchSize = 50;
    public const int MaxOutboxRetries = 5;
}

public static class OutboxMessageTypes
{
    public static readonly IReadOnlyList<string> EmailTypes = [ActivationEmail, PasswordResetEmail, StudyReminder];
    public static string ActivationPrefix(Guid userId) => $"activation:{userId}:";
    public static string ResendPrefix(Guid userId) => $"activation-resend:{userId}:";
    public static string PasswordResetPrefix(Guid userId) => $"password-reset:{userId}:";
    public static string StudyPrefix(Guid userId) => $"study:{userId:N}:";

    public const string ActivationEmail = "identity.email.activation";
    public const string StudyReminder = "identity.email.daily_study";
    public const string PasswordResetEmail = "identity.email.password_reset";
}

public static class IdentityErrorCodes
{
    public const string InvalidCredentials = "auth.invalid_credentials";
    public const string AccountBlocked = "auth.account_blocked";
    public const string AccountLockedOut = "auth.account_locked_out";
    public const string EmailNotConfirmed = "auth.email_not_confirmed";
    public const string TokenInvalidOrExpired = "auth.token_invalid_or_expired";
    public const string RefreshTokenInvalid = "auth.refresh_token_invalid";
    public const string RefreshTokenReused = "auth.refresh_token_reused";
    public const string ConsentRequired = "auth.consent_required";
    public const string LastAdminCannotBeRemoved = "admin.users.last_admin_conflict";
    public const string UserNotFound = "admin.users.not_found";
    public const string ProfileVersionConflict = "profile.version_conflict";
    public const string InvalidReturnUrl = "auth.invalid_return_url";
}
