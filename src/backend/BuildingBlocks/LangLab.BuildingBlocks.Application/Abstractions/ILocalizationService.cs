namespace LangLab.BuildingBlocks.Application.Abstractions;

public interface ILocalizationService
{
    string GetString(
        string key,
        string? locale = null,
        IReadOnlyDictionary<string, object?>? parameters = null);
}

public static class LocalizationKeys
{
    public const string EmailActivationSubject = "email.activation.subject";
    public const string EmailActivationTextBody = "email.activation.textBody";
    public const string EmailActivationHtmlBody = "email.activation.htmlBody";
    public const string EmailPasswordResetSubject = "email.passwordReset.subject";
    public const string EmailPasswordResetTextBody = "email.passwordReset.textBody";
    public const string EmailPasswordResetHtmlBody = "email.passwordReset.htmlBody";
}
