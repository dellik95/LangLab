using LangLab.Ai.Contracts;
using LangLab.Translation.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record PublicDemoTranslateRequest(
    string Text,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale)
{
    public const int TextLimit = 180;
    public bool HasValidText() => Text?.Trim().Length is > 0 and <= TextLimit;
}

public sealed class GuestTranslation(
    IContextualTranslator translator,
    IAiContentModerator moderator,
    ITranslationAdministrationStore store,
    IUserSessionAccessor session)
{
    public async Task<Outcome<TranslationResultDto>> TranslateAsync(
        Guid owner, PublicDemoTranslateRequest request, string traceId, CancellationToken ct)
    {
        if (!request.HasValidText())
            return (DomainFailure)ValidationFailure.ForField("text",
                $"Guest translation text must be between 1 and {PublicDemoTranslateRequest.TextLimit} characters.");

        var text = request.Text.Trim();
        var locale = Normalize(request.InstructionLocale, session.Current.UiLocale);
        var decision = await moderator.ModerateInputAsync(text, locale, ct);
        if (!decision.IsAllowed)
            return (DomainFailure)ValidationFailure.ForField("text", decision.UserFriendlyMessage ?? "Input blocked by safety moderation.");

        var input = new TranslateTextRequest(Normalize(request.SourceLanguage, locale),
            Normalize(request.TargetLanguage, DefaultLocales.Spanish), text, ProficiencyLevels.Cefr[0], InstructionLocale: locale);
        return await translator.TranslateAsync(owner, input, traceId, ct);
    }

    public Task DeleteAsync(Guid owner, CancellationToken ct) => store.DeleteGuestEntriesAsync(owner, ct);

    private static string Normalize(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToLowerInvariant();
}
