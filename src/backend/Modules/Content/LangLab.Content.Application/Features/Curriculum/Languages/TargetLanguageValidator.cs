using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.Languages;

public sealed class TargetLanguageValidator(ILanguageRegistryReader languageRegistry)
{
    public Task<Outcome<LanguageProfileDto>> ValidateActiveLanguageAsync(
        string? rawCode,
        CancellationToken cancellationToken = default) =>
        LanguageCode.Create(rawCode) switch
        {
            DomainFailure failure => Task.FromResult<Outcome<LanguageProfileDto>>(failure),
            LanguageCode code => ValidateRegisteredLanguageAsync(code, cancellationToken)
        };

    private async Task<Outcome<LanguageProfileDto>> ValidateRegisteredLanguageAsync(
        LanguageCode code,
        CancellationToken cancellationToken)
    {
        var language = await languageRegistry.FindActiveByCodeAsync(code.Value, cancellationToken);
        if (language is null || !language.IsEnabled)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.TargetLanguage,
                $"Target language '{code.Value}' is not supported or is disabled.",
                ContentErrorCodes.LanguageDisabled);
        }

        return language;
    }
}
