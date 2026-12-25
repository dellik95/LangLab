using static LangLab.Ai.Application.Features.Roleplay.RoleplayProjection;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Features.Roleplay.Sessions;

public sealed class ListScenariosQueryHandler
{
    public Task<IReadOnlyList<RoleplayScenarioDto>> HandleAsync(string? targetLanguage, string? instructionLocale) =>
        Task.FromResult(RoleplayScenarioCatalog.ListLocalized(
            string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage,
            NormalizeLocale(instructionLocale)));
}
