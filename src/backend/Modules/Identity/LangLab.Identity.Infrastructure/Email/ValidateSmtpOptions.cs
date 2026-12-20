using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Email;

internal sealed class ValidateSmtpOptions : IValidateOptions<SmtpOptions>
{
    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (string.IsNullOrWhiteSpace(options.Host) || options.Port is <= 0 or > 65535)
            errors.AddError("Smtp requires a valid host and port.");
        if (!System.Net.Mail.MailAddress.TryCreate(options.FromEmail, out _))
            errors.AddError("Smtp:FromEmail is invalid.");
        if (string.IsNullOrWhiteSpace(options.Username) != string.IsNullOrWhiteSpace(options.Password))
            errors.AddError("Configure both Smtp username and password.");
        return errors.Build();
    }
}
