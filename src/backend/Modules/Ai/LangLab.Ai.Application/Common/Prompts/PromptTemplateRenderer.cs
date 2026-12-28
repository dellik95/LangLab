using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Common.Prompts;

public sealed record PromptRenderParameters(
    string TargetLanguage,
    string TargetVariant,
    string InstructionLocale,
    string LevelScale,
    string LevelCode);

public sealed record RenderedPrompt(
    string SystemPrompt,
    PromptRenderParameters Parameters,
    string LanguageOverrideKey);

public static class LanguagePromptOverrides
{
    private static readonly Dictionary<string, string> Overrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["es"] =
            "Spanish pedagogical rules: distinguish ser vs estar and por vs para clearly when relevant, " +
            "note grammatical gender/number agreement, indicate formal (usted) vs informal (tú) register, " +
            "and preserve all Spanish diacritics and punctuation (á, é, í, ó, ú, ñ, ü, ¡, ¿).",
        ["de"] =
            "German pedagogical rules: note noun gender (der/die/das), grammatical case (Nominativ/Akkusativ/Dativ/Genitiv), " +
            "verb position (V2 / subordinate clause final verb), and preserve umlauts and ß.",
        ["fr"] =
            "French pedagogical rules: note grammatical gender, liaison or contractions (du/au/l'), " +
            "register (tu/vous), and preserve all French accents (é, è, ê, ç, à, ù)."
    };

    public static string GetOverride(string targetLanguage)
    {
        var normalized = targetLanguage.Trim().ToLowerInvariant();
        return Overrides.TryGetValue(normalized, out var rule)
            ? rule
            : $"Provide concise, accurate grammatical and register notes tailored to target language '{normalized}'.";
    }

    public static string GetOverrideKey(string targetLanguage)
    {
        var normalized = targetLanguage.Trim().ToLowerInvariant();
        return Overrides.ContainsKey(normalized) ? $"{normalized}-v1" : "generic-v1";
    }
}

public sealed partial class PromptTemplateRenderer
{
    [GeneratedRegex(@"\{[A-Za-z0-9_]+\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();

    public Outcome<RenderedPrompt> Render(
        string template,
        PromptRenderParameters parameters,
        string? languageOverridesJson = null)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "template",
                "Prompt template cannot be empty.",
                AiErrorCodes.UnresolvedPromptPlaceholder));
        }

        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(parameters.TargetLanguage)) missing.Add("targetLanguage");
        if (string.IsNullOrWhiteSpace(parameters.TargetVariant)) missing.Add("targetVariant");
        if (string.IsNullOrWhiteSpace(parameters.InstructionLocale)) missing.Add("instructionLocale");
        if (string.IsNullOrWhiteSpace(parameters.LevelScale)) missing.Add("levelScale");
        if (string.IsNullOrWhiteSpace(parameters.LevelCode)) missing.Add("levelCode");

        if (missing.Count > 0)
        {
            return new DomainFailure(ValidationFailure.ForField(
                "promptParameters",
                $"Missing required prompt parameters: {string.Join(", ", missing)}.",
                AiErrorCodes.UnresolvedPromptPlaceholder));
        }

        var normalized = new PromptRenderParameters(
            parameters.TargetLanguage.Trim().ToLowerInvariant(),
            parameters.TargetVariant.Trim(),
            parameters.InstructionLocale.Trim().ToLowerInvariant(),
            parameters.LevelScale.Trim().ToUpperInvariant(),
            parameters.LevelCode.Trim().ToUpperInvariant());

        var overrideText = LanguagePromptOverrides.GetOverride(normalized.TargetLanguage);
        var overrideKey = LanguagePromptOverrides.GetOverrideKey(normalized.TargetLanguage);

        if (TryParseLanguageOverrides(languageOverridesJson, out var customOverrides, out var parseError))
        {
            if (customOverrides.TryGetValue(normalized.TargetLanguage, out var customRule)
                && !string.IsNullOrWhiteSpace(customRule))
            {
                overrideText = $"{overrideText}\n{customRule.Trim()}";
                overrideKey = $"{normalized.TargetLanguage}-custom";
            }
        }
        else if (!string.IsNullOrWhiteSpace(parseError))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "languageOverridesJson",
                parseError,
                AiErrorCodes.InvalidLanguageOverrides));
        }

        var rendered = template
            .Replace("{targetLanguage}", normalized.TargetLanguage, StringComparison.Ordinal)
            .Replace("{targetVariant}", normalized.TargetVariant, StringComparison.Ordinal)
            .Replace("{instructionLocale}", normalized.InstructionLocale, StringComparison.Ordinal)
            .Replace("{levelScale}", normalized.LevelScale, StringComparison.Ordinal)
            .Replace("{levelCode}", normalized.LevelCode, StringComparison.Ordinal)
            .Replace("{languageOverrides}", overrideText, StringComparison.Ordinal);

        var unresolved = PlaceholderRegex()
            .Matches(rendered)
            .Select(m => m.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (unresolved.Length > 0)
        {
            return new DomainFailure(ValidationFailure.ForField(
                "promptTemplate",
                $"Unresolved prompt placeholders detected before LLM call: {string.Join(", ", unresolved)}.",
                AiErrorCodes.UnresolvedPromptPlaceholder));
        }

        return new RenderedPrompt(rendered, normalized, overrideKey);
    }

    public static bool TryParseLanguageOverrides(
        string? json,
        out Dictionary<string, string> overrides,
        out string? error)
    {
        overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "Language overrides JSON must be an object mapping language codes to instructions.";
                return false;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String)
                {
                    error = $"Language override for '{prop.Name}' must be a string.";
                    return false;
                }

                overrides[prop.Name.Trim().ToLowerInvariant()] = prop.Value.GetString() ?? string.Empty;
            }

            return true;
        }
        catch (JsonException ex)
        {
            error = $"Invalid languageOverridesJson: {ex.Message}";
            return false;
        }
    }
}
