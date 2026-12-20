using LangLab.BuildingBlocks.Application.Configuration;
using Microsoft.Extensions.Options;

namespace LangLab.Identity.Infrastructure.Email;

internal sealed class ValidatePublicAppOptions : IValidateOptions<PublicAppOptions>
{
    public ValidateOptionsResult Validate(string? name, PublicAppOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            errors.AddError("PublicApp:BaseUrl must be an absolute HTTP(S) URL.");
        return errors.Build();
    }
}
