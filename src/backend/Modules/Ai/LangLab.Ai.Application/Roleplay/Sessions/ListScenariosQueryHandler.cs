using static LangLab.Ai.Application.Roleplay.RoleplayProjection;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Roleplay.Sessions;

public sealed class ListScenariosQueryHandler
{
    public Task<IReadOnlyList<RoleplayScenarioDto>> HandleAsync(string? targetLanguage, string? instructionLocale) =>
        Task.FromResult(RoleplayScenarioCatalog.ListLocalized(
            string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage,
            NormalizeLocale(instructionLocale)));
}
