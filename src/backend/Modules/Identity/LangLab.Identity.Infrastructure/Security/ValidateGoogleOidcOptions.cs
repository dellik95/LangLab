using LangLab.Identity.Application.Features.Security;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Security;

internal sealed class ValidateGoogleOidcOptions : IValidateOptions<GoogleOidcOptions>
{
    public ValidateOptionsResult Validate(string? name, GoogleOidcOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (string.IsNullOrWhiteSpace(options.ClientId) != string.IsNullOrWhiteSpace(options.ClientSecret))
            errors.AddError("Configure both Google OIDC credentials.");
        if (!string.IsNullOrWhiteSpace(options.ClientId) && !string.IsNullOrWhiteSpace(options.RedirectUri)
            && (!Uri.TryCreate(options.RedirectUri, UriKind.Absolute, out var redirect) || redirect.Scheme is not ("http" or "https")))
            errors.AddError("Oidc:Google:RedirectUri must be an absolute HTTP(S) URL.");
        return errors.Build();
    }
}
