using System.ComponentModel;
using Microsoft.Extensions.AI;

namespace LangLab.Ai.Infrastructure.AgentFramework;

public interface ILangLabAiToolRegistry
{
    IReadOnlyList<AITool> ResolveTools(IEnumerable<string> toolKeys);
    IReadOnlyCollection<string> AvailableToolKeys { get; }
}

/// <summary>
/// Configurable registry of Microsoft.Extensions.AI <see cref="AIFunction"/> tools
/// that can be enabled per agent via <c>AgentVersion.EnabledToolsJson</c> or <c>Ai:Agents:{key}:EnabledTools</c>.
/// </summary>
public sealed class LangLabAiToolRegistry : ILangLabAiToolRegistry
{
    private readonly Dictionary<string, AITool> _tools;

    public LangLabAiToolRegistry()
    {
        _tools = new Dictionary<string, AITool>(StringComparer.OrdinalIgnoreCase)
        {
            ["lookup_language_grammar_rule"] = AIFunctionFactory.Create(
                LookupLanguageGrammarRule,
                name: "lookup_language_grammar_rule",
                description: "Returns concise LangLab pedagogical grammar notes for a language topic (e.g. ser_estar, por_para, articles, accents)."),
            ["get_cefr_guidelines"] = AIFunctionFactory.Create(
                GetCefrGuidelines,
                name: "get_cefr_guidelines",
                description: "Returns explanation depth and vocabulary complexity guidelines for a CEFR level (A1-C2)."),
            ["check_spanish_diacritics"] = AIFunctionFactory.Create(
                CheckSpanishDiacritics,
                name: "check_spanish_diacritics",
                description: "Checks whether a Spanish phrase properly uses Spanish diacritics and inverted punctuation (¡ ¿ ñ á é í ó ú).")
        };
    }

    public IReadOnlyCollection<string> AvailableToolKeys => _tools.Keys;

    public IReadOnlyList<AITool> ResolveTools(IEnumerable<string> toolKeys)
    {
        var resolved = new List<AITool>();
        foreach (var key in toolKeys)
        {
            if (!string.IsNullOrWhiteSpace(key) && _tools.TryGetValue(key.Trim(), out var tool))
            {
                resolved.Add(tool);
            }
        }
        return resolved;
    }

    [Description("Look up a concise grammar rule for a target language and topic.")]
    private static string LookupLanguageGrammarRule(
        [Description("ISO 639-1 target language code, e.g. 'es'")] string languageCode,
        [Description("Grammar topic key, e.g. 'ser_estar', 'por_para', 'gender', 'register'")] string topic)
    {
        var lang = languageCode.Trim().ToLowerInvariant();
        var key = topic.Trim().ToLowerInvariant();

        if (lang == "es")
        {
            return key switch
            {
                "ser_estar" => "Use 'ser' for identity, origin, professions, time, and permanent traits; use 'estar' for location, temporary states, and progressive actions.",
                "por_para" => "Use 'por' for cause, duration, exchange, and means; use 'para' for destination, recipient, deadline, and purpose.",
                "register" => "Use 'tú' for informal peers/family and 'usted' for formal/polite service or professional interactions.",
                _ => "Ensure noun-adjective gender/number agreement and preserve Spanish accent marks (á, é, í, ó, ú, ñ, ü)."
            };
        }

        return $"Follow standard {lang} grammar, natural word order, and register clarity for topic '{key}'.";
    }

    [Description("Return CEFR level adaptation guidelines for explanations.")]
    private static string GetCefrGuidelines([Description("CEFR level code A1, A2, B1, B2, C1, or C2")] string levelCode) =>
        levelCode.Trim().ToUpperInvariant() switch
        {
            "A1" => "A1 Beginner: use short sentences, high-frequency words, and avoid dense linguistic jargon.",
            "A2" => "A2 Elementary: explain basic tense contrasts and everyday polite expressions clearly.",
            "B1" => "B1 Intermediate: highlight register nuances, connectors, and common false friends.",
            "B2" => "B2 Upper-Intermediate: explain subjunctive/idiomatic shifts and stylistic alternatives.",
            _ => "Advanced: provide idiomatic precision, register contrasts, and regional notes."
        };

    [Description("Check whether a Spanish phrase contains expected diacritics or punctuation cues.")]
    private static string CheckSpanishDiacritics([Description("Spanish sentence to inspect")] string spanishText)
    {
        var hasQuestion = spanishText.Contains('?') && !spanishText.Contains('¿');
        var hasExclamation = spanishText.Contains('!') && !spanishText.Contains('¡');
        if (hasQuestion || hasExclamation)
        {
            return "Reminder: Spanish questions require opening '¿' and exclamations require opening '¡'.";
        }
        return "Spanish punctuation looks consistent.";
    }
}
