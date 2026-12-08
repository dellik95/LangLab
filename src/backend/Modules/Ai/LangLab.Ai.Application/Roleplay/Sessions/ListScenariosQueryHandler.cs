using static LangLab.Ai.Application.Roleplay.RoleplayProjection;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Roleplay.Sessions;

public sealed class ListScenariosQueryHandler
{
    public IReadOnlyList<RoleplayScenarioDto> Handle(string? targetLanguage, string? instructionLocale) =>
        RoleplayScenarioCatalog.ListLocalized(
            string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage,
            NormalizeLocale(instructionLocale));
}
