using System.Text.RegularExpressions;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record TranslationQualityAssessment(string Status, string? Reason = null)
{
    public bool IsRejected => Status == TranslationQualityStatuses.Rejected;
}

/// <summary>
/// Deterministic quality gate for generated translations (TR09).
/// Rejects clearly broken outputs (empty, dropped numbers, wrong target/explanation script on full sentences)
/// and flags ambiguous short words, proper nouns, or potential negation mismatches as uncertain
/// so they are never auto-promoted to curated lexemes.
/// </summary>
public static partial class TranslationQualityValidator
{
    private const int MinSentenceWordsForScriptReject = 4;
    private const int MinSentenceLettersForScriptReject = 20;
    private const int MinExplanationLettersForScriptReject = 20;

    private static readonly HashSet<string> NegationTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "no", "nunca", "jamás", "jamas", "nada", "nadie", "tampoco", "ningún", "ningun", "ninguno", "ninguna", "sin",
        "не", "ні", "ніколи", "нічого", "ніхто", "жоден", "жодна", "жодне", "жодного", "без",
        "not", "never", "nothing", "nobody", "neither", "nor", "without"
    };

    public static TranslationQualityAssessment Assess(TranslateTextRequest request, string? translation, string? explanation)
    {
        var translated = translation?.Trim() ?? string.Empty;
        if (translated.Length == 0 || translated.Length > TranslationLimits.OutputMaxLength)
            return new(TranslationQualityStatuses.Rejected, TranslationQualityReasons.EmptyOrTooLong);

        // 1. Numeric preservation: if the source contains digits, ensure they survive translation.
        var sourceNumbers = ExtractNumbers(request.Text);
        if (sourceNumbers.Count > 0)
        {
            var translatedNumbers = ExtractNumbers(translated);
            if (sourceNumbers.Any(n => !translatedNumbers.Contains(n)))
                return new(TranslationQualityStatuses.Rejected, TranslationQualityReasons.NumbersDropped);
        }

        // 2. Explanation locale script check for explain operations.
        if (request.Operation == TranslationOperations.Explain && !string.IsNullOrWhiteSpace(explanation))
        {
            var (expCyrillic, expLatin) = CountScripts(explanation);
            var expLetters = expCyrillic + expLatin;
            if (expLetters >= MinExplanationLettersForScriptReject)
            {
                if (request.InstructionLocale == "uk" && expCyrillic == 0)
                    return new(TranslationQualityStatuses.Rejected, TranslationQualityReasons.WrongExplanationLocale);
                if (request.InstructionLocale == "en" && expLatin == 0 && expCyrillic > 0)
                    return new(TranslationQualityStatuses.Rejected, TranslationQualityReasons.WrongExplanationLocale);
            }
        }

        // 3. Target script check.
        var (cyrillic, latin) = CountScripts(translated);
        var letters = cyrillic + latin;
        var words = CountWords(translated);
        var scriptMismatch = (request.TargetLanguage == "uk" && cyrillic == 0 && latin > 0) ||
            (request.TargetLanguage is "es" or "en" && latin == 0 && cyrillic > 0);
        if (scriptMismatch)
        {
            if (words >= MinSentenceWordsForScriptReject && letters >= MinSentenceLettersForScriptReject)
                return new(TranslationQualityStatuses.Rejected, TranslationQualityReasons.WrongTargetLanguage);
            return new(TranslationQualityStatuses.Uncertain, TranslationQualityReasons.AmbiguousTargetScript);
        }

        // 4. Negation heuristic on multi-word sentences (flags as uncertain rather than hard-rejecting idioms).
        if (HasDroppedNegation(request.Text, translated))
            return new(TranslationQualityStatuses.Uncertain, TranslationQualityReasons.NegationMismatch);

        // 5. Identical echo with letters (likely proper noun, loanword, or untranslated short term).
        if (letters >= 2 && string.Equals(request.Text.Trim(), translated, StringComparison.OrdinalIgnoreCase))
            return new(TranslationQualityStatuses.Uncertain, TranslationQualityReasons.UnchangedText);

        return new(TranslationQualityStatuses.Verified);
    }

    private static HashSet<string> ExtractNumbers(string text)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in NumberPattern().Matches(text))
            set.Add(m.Value.Replace(',', '.'));
        return set;
    }

    private static (int Cyrillic, int Latin) CountScripts(string text)
    {
        var cyrillic = 0;
        var latin = 0;
        foreach (var ch in text)
        {
            if (ch is >= '\u0400' and <= '\u04FF') cyrillic++;
            else if (char.IsLetter(ch) && ch <= '\u024F') latin++;
        }
        return (cyrillic, latin);
    }

    private static int CountWords(string text) => WordPattern().Matches(text).Count;

    private static bool HasDroppedNegation(string source, string translated)
    {
        var sourceWords = WordPattern().Matches(source).Select(m => m.Value).ToArray();
        var targetWords = WordPattern().Matches(translated).Select(m => m.Value).ToArray();
        if (sourceWords.Length < 3 || targetWords.Length < 3) return false;
        var sourceHasNegation = sourceWords.Any(IsNegationToken);
        if (!sourceHasNegation) return false;
        var targetHasNegation = targetWords.Any(IsNegationToken);
        return !targetHasNegation;
    }

    private static bool IsNegationToken(string token) =>
        NegationTokens.Contains(token) || token.EndsWith("n't", StringComparison.OrdinalIgnoreCase) ||
        token.EndsWith("n’t", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\d{2,}(?:[.,]\d+)?|\d+[.,]\d+", RegexOptions.CultureInvariant)]
    private static partial Regex NumberPattern();

    [GeneratedRegex(@"[\p{L}'’]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
