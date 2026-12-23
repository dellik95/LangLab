using LangLab.Billing.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Infrastructure.Gateways;

internal sealed class ValidateTranslationLimits : IValidateOptions<TranslationLimits>
{
    public ValidateOptionsResult Validate(string? name, TranslationLimits options) =>
        options.Free >= 0 && options.Pro > options.Free && options.Ultra > options.Pro && options.Team > options.Ultra
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{TranslationLimits.SectionName} must satisfy 0 <= Free < Pro < Ultra < Team.");
}
