using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Speaking;

public sealed record SpeechAnalysis(string Transcript, int Accuracy, int? Fluency)
{
    public int Overall => Fluency.HasValue ? Accuracy * (100 + Fluency.Value) / 200 : Accuracy;
}

public interface ISpeechAnalyzer
{
    Task<Outcome<SpeechAnalysis>> AnalyzeAsync(byte[] audio, string language, string expected, CancellationToken ct);
}
