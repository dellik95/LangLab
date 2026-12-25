using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure.Providers;

internal sealed class ValidateSpeechOptions : IValidateOptions<SpeechOptions>
{
    public ValidateOptionsResult Validate(string? name, SpeechOptions options)
    {
        if (options.Provider == SpeechProviderKind.Disabled) return ValidateOptionsResult.Success;
        var errors = new ValidateOptionsResultBuilder();
        if (!options.IsConfigured)
            errors.AddError("Speech requires a supported provider and its endpoint or Azure credentials.");
        if (options.TimeoutSeconds <= 0)
            errors.AddError("Speech:TimeoutSeconds must be positive.");
        if (string.IsNullOrWhiteSpace(options.BlobConnectionString) && string.IsNullOrWhiteSpace(options.StorageAccountName))
            errors.AddError("Speech requires ConnectionStrings:SpeechBlobs or Storage:AccountName.");
        if (!string.IsNullOrWhiteSpace(options.PublicBlobBaseUrl)
            && (!Uri.TryCreate(options.PublicBlobBaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")))
            errors.AddError("Speech:PublicBlobBaseUrl must be an absolute HTTP(S) URL.");
        return errors.Build();
    }
}
