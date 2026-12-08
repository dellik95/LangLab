using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Placement;

public sealed class GetPlacementTestQueryHandler
{
    public Task<PlacementTestDto> HandleAsync(string? targetLanguage, string? instructionLocale) =>
        Task.FromResult(PlacementQuestionBank.BuildClientTest(targetLanguage, instructionLocale));
}
