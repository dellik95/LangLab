using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed class ListSpeakingPromptsQueryHandler
{
    public Task<IReadOnlyList<SpeakingPromptDto>> HandleAsync(string? targetLanguage, string? instructionLocale) =>
        Task.FromResult(SpeakingPromptCatalog.ListLocalized(targetLanguage, instructionLocale));
}
