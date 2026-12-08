using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Placement;

public sealed class GetPlacementTestQueryHandler
{
    public PlacementTestDto Handle(string? targetLanguage, string? instructionLocale) =>
        PlacementQuestionBank.BuildClientTest(targetLanguage, instructionLocale);
}
