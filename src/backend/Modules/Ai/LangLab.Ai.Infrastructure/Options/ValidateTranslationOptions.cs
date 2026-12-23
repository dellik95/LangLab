using LangLab.Ai.Application.Translation;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Translation;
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
        if (!string.IsNullOrWhiteSpace(options.Google.Project) && options.Google.Location != GoogleTranslationOptions.EuLocation)
            errors.AddError("Translation:Google:Location must match the supported EU location.");
        if (!TranslationEndpoints.RegionAllowed(TranslationProviderNames.Azure, options.Azure.Region))
            errors.AddError("Translation:Azure:Region must match an allowed EU region.");
        foreach (var direction in options.Azure.Directions.Concat(options.Google.Directions))
        {
            var pair = direction?.Split('>');
            if (pair is not [var source, var target] || source == target ||
                !TranslationGeneration.IsLanguageCode(source) || !TranslationGeneration.IsLanguageCode(target))
                errors.AddError("Translation directions must use two distinct language codes, e.g. es>uk.");
        }

        return errors.Build();
    }
}
