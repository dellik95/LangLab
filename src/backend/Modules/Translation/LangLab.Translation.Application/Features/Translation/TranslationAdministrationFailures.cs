using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Translation.Application.Features.Translation;

internal static class TranslationAdministrationFailures
{
    internal static DomainFailure Missing() => new NotFoundFailure("translation.not_found", "Translation or provider not found.");

    internal static DomainFailure Conflict() => new ConflictFailure("translation.conflict", "Translation already exists or its revision changed.");

    internal static DomainFailure Invalid() => ValidationFailure.ForField("request", "Invalid translation administration request.");
}
