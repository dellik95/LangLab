using System.Text.Json;
using System.Text.Json.Serialization;
using static LangLab.Placement.Application.Features.Placement.PlacementAssessment;

namespace LangLab.Placement.Application.Features.Placement;

internal sealed record PlacementBank(string Language, string Scale, int Version, string[] Bands,
    string StartingBand, Dictionary<string, int> MinimumScorePercent, int MasteryPercent,
    int ObjectiveCount, QuestionDef[] Questions)
{
    internal static PlacementBank[] LoadAll()
    {
        var assembly = typeof(PlacementBank).Assembly;
        var banks = assembly.GetManifestResourceNames()
            .Where(n => n.Contains(".Placement.Banks.", StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(Load).ToArray();
        // Attempts persist language and version. Do not reuse a version for a different scale.
        if (banks.Length == 0 || banks.DistinctBy(b => (b.Language.ToLowerInvariant(), b.Version)).Count() != banks.Length)
            throw new InvalidDataException("Placement banks require distinct language/version pairs.");
        return banks;
    }

    private static PlacementBank Load(string resource)
    {
        using var stream = typeof(PlacementBank).Assembly.GetManifestResourceStream(resource)!;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        var bank = JsonSerializer.Deserialize<PlacementBank>(stream, options) ?? throw new InvalidDataException(resource);
        if (bank.Version <= 0 || string.IsNullOrWhiteSpace(bank.Language) || string.IsNullOrWhiteSpace(bank.Scale)
            || bank.ObjectiveCount is < 2 or > 28 || !bank.Bands.Contains(bank.StartingBand)
            || bank.Bands.Distinct(StringComparer.OrdinalIgnoreCase).Count() != bank.Bands.Length
            || bank.MasteryPercent is < 1 or > 100
            || bank.Bands.Skip(1).Any(b => !bank.MinimumScorePercent.TryGetValue(b, out var pct) || pct is < 0 or > 100)
            || bank.Questions.DistinctBy(q => q.Id, StringComparer.OrdinalIgnoreCase).Count() != bank.Questions.Length
            || bank.Questions.Any(q => string.IsNullOrWhiteSpace(q.Id) || string.IsNullOrWhiteSpace(q.PromptEn)
                || string.IsNullOrWhiteSpace(q.PromptUk) || (q.Options.Count > 0 && (q.CorrectIndex < 0 || q.CorrectIndex >= q.Options.Count)))
            || bank.Questions.Any(q => !bank.Bands.Contains(q.LevelBand))
            || bank.Questions.Count(q => q.Kind is not ("phrase" or "writing")) < bank.ObjectiveCount
            || !bank.Questions.Any(q => q.Kind == "phrase") || !bank.Questions.Any(q => q.Kind == "writing"))
            throw new InvalidDataException($"Invalid placement bank {resource}.");
        return bank;
    }

    internal bool Supports(string language, string scale) =>
        string.Equals(Language, language, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Scale, scale, StringComparison.OrdinalIgnoreCase);
}
