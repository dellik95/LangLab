using Microsoft.Extensions.Options;

namespace LangLab.Content.Infrastructure.Cms;

internal sealed class ValidateMediaOptions : IValidateOptions<MediaOptions>
{
    public ValidateOptionsResult Validate(string? name, MediaOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (string.IsNullOrWhiteSpace(options.LocalStoragePath)
            || options.LocalStoragePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            errors.AddError("Media:LocalStoragePath requires a valid directory path.");
        return errors.Build();
    }
}
