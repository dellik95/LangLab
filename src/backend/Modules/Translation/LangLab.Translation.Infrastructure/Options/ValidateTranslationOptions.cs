using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Infrastructure.Translation;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure.Options;

internal sealed class ValidateTranslationOptions(
    IEnumerable<ITranslationProviderPolicyStrategy> providerPolicies) : IValidateOptions<TranslationOptions>
{
    public ValidateOptionsResult Validate(string? name, TranslationOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (options.MonthlyCharacterLimit <= 0)
            errors.AddError("Translation:MonthlyCharacterLimit must be positive.");
        if (options.CacheSeconds < 1 || options.CacheSeconds > TimeSpan.SecondsPerDay)
            errors.AddError($"Translation:CacheSeconds must be between 1 and {TimeSpan.SecondsPerDay}.");
        if (options.InteractiveNmtBudgetSeconds is < 1 or > 120)
            errors.AddError("Translation:InteractiveNmtBudgetSeconds must be between 1 and 120.");
        if (options.InteractiveNmtAttemptTimeoutSeconds is < 1 or > 60)
            errors.AddError("Translation:InteractiveNmtAttemptTimeoutSeconds must be between 1 and 60.");
        if (options.MaxNmtAttemptsPerProvider is < 1 or > 5)
            errors.AddError("Translation:MaxNmtAttemptsPerProvider must be between 1 and 5.");
        if (options.AiBudgetSeconds is < 5 or > 180)
            errors.AddError("Translation:AiBudgetSeconds must be between 5 and 180.");
        if (options.TicketWaitMaxSeconds is < 1 or > 60)
            errors.AddError("Translation:TicketWaitMaxSeconds must be between 1 and 60.");
        if (options.AttemptRecoveryCutoffSeconds is < 30 or > 3600)
            errors.AddError("Translation:AttemptRecoveryCutoffSeconds must be between 30 and 3600.");

        foreach (var policy in providerPolicies)
        {
            policy.ValidateOptions(options, errors);
            foreach (var direction in policy.GetDirections(options))
            {
                var pair = direction?.Split('>');
                if (pair is not [var source, var target] || source == target ||
                    !TranslationGeneration.IsLanguageCode(source) || !TranslationGeneration.IsLanguageCode(target))
                    errors.AddError("Translation directions must use two distinct language codes, e.g. es>uk.");
            }
        }

        return errors.Build();
    }
}
