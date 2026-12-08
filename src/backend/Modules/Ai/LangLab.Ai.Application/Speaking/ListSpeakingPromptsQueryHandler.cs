using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Speaking;

public sealed class ListSpeakingPromptsQueryHandler
{
    public IReadOnlyList<SpeakingPromptDto> Handle(string? targetLanguage, string? instructionLocale) =>
        SpeakingPromptCatalog.ListLocalized(targetLanguage, instructionLocale);
}
