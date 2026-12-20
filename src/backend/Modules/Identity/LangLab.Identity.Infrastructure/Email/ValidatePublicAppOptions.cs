using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Email;

internal sealed class ValidatePublicAppOptions : IValidateOptions<PublicAppOptions>
{
    public ValidateOptionsResult Validate(string? name, PublicAppOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            errors.AddError("PublicApp:BaseUrl must be an absolute HTTP(S) URL.");
        return errors.Build();
    }
}
