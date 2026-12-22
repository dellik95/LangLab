using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Options;

internal sealed class ValidateTranslationOptions : IValidateOptions<TranslationOptions>
{
    public ValidateOptionsResult Validate(string? name, TranslationOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (options.MonthlyCharacterLimit <= 0)
            errors.AddError("Translation:MonthlyCharacterLimit must be positive.");
        if (options.CacheSeconds < 1 || options.CacheSeconds > TimeSpan.SecondsPerDay)
            errors.AddError($"Translation:CacheSeconds must be between 1 and {TimeSpan.SecondsPerDay}.");
        if (!string.IsNullOrWhiteSpace(options.Google.Project) && string.IsNullOrWhiteSpace(options.Google.Location))
            errors.AddError("Translation:Google:Location is required when Translation:Google:Project is configured.");

        return errors.Build();
    }
}
