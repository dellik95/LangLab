using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

using LangLab.Content.Application.Features.Curriculum.Import;

namespace LangLab.Content.Infrastructure.Import;

internal sealed partial class LessonAssetsEnricher
{
    private void AddVocabulary(ImportLesson lesson, HandbookDoc handbook, LanguageCode langCode,
        SpanishTextNormalizer normalizer, AssetIndex index, Counts counts)
    {
        // 4. Vocabulary lexemes extracted from reviewLists, examples, and alphabet letters (+ localized translations)
        var candidates = ExtractLexemeCandidates(handbook);
        var localizedLexemeMap = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (handbook.Localizations is { Count: > 0 })
        {
            foreach (var (locKey, locDoc) in handbook.Localizations)
            {
                var normLoc = locKey.Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normLoc)) continue;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var lc in ExtractLexemeCandidates(locDoc))
                {
                    map.TryAdd(lc.Lemma, lc.Translation);
                }
                localizedLexemeMap[normLoc] = map;
            }
        }

        var lexPos = FirstGeneratedPosition;
        foreach (var candidate in candidates.Take(MaxLexemesPerLesson))
        {
            var norm = normalizer.Normalize(candidate.Lemma);
            if (string.IsNullOrWhiteSpace(norm))
            {
                continue;
            }

            var pos = InferPartOfSpeech(candidate.Lemma);
            var key = $"{norm}|{pos}";

            Guid lexemeId;
            if (index.Lexemes.TryGetValue(key, out var existingId))
            {
                lexemeId = existingId;
            }
            else
            {
                var ipa = string.IsNullOrWhiteSpace(candidate.Ipa)
                    ? null
                    : Truncate(
                        candidate.Ipa.StartsWith('/') ? candidate.Ipa : $"/{candidate.Ipa.Trim('/')}/",
                        VocabularyLimits.PronunciationMaxLength);

                if (Lexeme.Create(langCode, candidate.Lemma, norm, pos, lesson.LevelCode, "{}", ipa).Value is not Lexeme lexeme)
                {
                    continue;
                }

                lexeme.UpsertTranslation(
                    lesson.InstructionLocale,
                    Truncate(candidate.Translation, VocabularyLimits.TranslationMaxLength),
                    string.IsNullOrWhiteSpace(candidate.Notes) ? null : Truncate(candidate.Notes, VocabularyLimits.NotesMaxLength));

                foreach (var (locCode, trMap) in localizedLexemeMap)
                {
                    if (trMap.TryGetValue(candidate.Lemma, out var locTr) && !string.IsNullOrWhiteSpace(locTr))
                    {
                        lexeme.UpsertTranslation(locCode, Truncate(locTr, VocabularyLimits.TranslationMaxLength));
                    }
                }

                dbContext.Lexemes.Add(lexeme);
                index.Lexemes[key] = lexeme.Id;
                lexemeId = lexeme.Id;
                counts.CreatedLexemes++;
            }

            if (index.LexemeLinks.Add((lesson.Id, lexemeId)))
            {
                var example = Truncate(candidate.ContextExample, VocabularyLimits.ExampleMaxLength);
                dbContext.LessonLexemes.Add(LessonLexeme.Create(lesson.Id, lexemeId, lexPos++, example));
                counts.LinkedLexemes++;
            }
        }
    }

    private static List<LexemeCandidate> ExtractLexemeCandidates(HandbookDoc handbook)
    {
        var results = new List<LexemeCandidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string? rawTerm, string? rawTranslation, string? ipa, string? contextExample, string? notes = null)
        {
            var term = (rawTerm ?? string.Empty).Trim();
            var translation = (rawTranslation ?? string.Empty).Trim();
            if (term.Length < 2 || term.Length > MaxLexemeLemmaLength || string.IsNullOrWhiteSpace(translation))
            {
                return;
            }

            if (term.Contains("___", StringComparison.Ordinal) || term.Contains('—'))
            {
                return;
            }

            if (!seen.Add(term))
            {
                return;
            }

            results.Add(new LexemeCandidate(
                term,
                translation,
                ipa,
                string.IsNullOrWhiteSpace(contextExample) ? $"{term} — {translation}" : contextExample.Trim(),
                notes));
        }

        // Priority 1: explicit review checklists (e.g., Unit 1)
        foreach (var list in handbook.ReviewLists ?? [])
        {
            foreach (var item in list.Items ?? [])
            {
                TryAdd(item.Term, item.Meaning, null, $"{item.Term} — {item.Meaning}", list.Title);
            }
        }

        // Priority 2: handbook examples (words & concise phrases with IPA)
        foreach (var section in handbook.Sections ?? [])
        {
            foreach (var block in section.Blocks ?? [])
            {
                foreach (var ex in block.Examples ?? [])
                {
                    TryAdd(ex.Target, ex.Translation, ex.Ipa, ex.Target);
                }
            }
        }

        // Priority 3: alphabet sample words (Unit 1)
        foreach (var section in handbook.Sections ?? [])
        {
            foreach (var letter in section.Letters ?? [])
            {
                TryAdd(letter.Word, letter.Translation, null, $"{letter.Word} ({letter.Letter}) — {letter.Translation}", letter.Note);
            }
        }

        return results;
    }

    private static string InferPartOfSpeech(string lemma)
    {
        var lower = lemma.Trim().ToLowerInvariant();
        if (lower.StartsWith("el ", StringComparison.Ordinal) ||
            lower.StartsWith("la ", StringComparison.Ordinal) ||
            lower.StartsWith("los ", StringComparison.Ordinal) ||
            lower.StartsWith("las ", StringComparison.Ordinal) ||
            lower.StartsWith("un ", StringComparison.Ordinal) ||
            lower.StartsWith("una ", StringComparison.Ordinal))
        {
            return "noun";
        }

        if (!lower.Contains(' ') && !lower.Contains('¿') && !lower.Contains('¡'))
        {
            if (lower.EndsWith("ar", StringComparison.Ordinal) ||
                lower.EndsWith("er", StringComparison.Ordinal) ||
                lower.EndsWith("ir", StringComparison.Ordinal) ||
                lower.EndsWith("arse", StringComparison.Ordinal) ||
                lower.EndsWith("erse", StringComparison.Ordinal) ||
                lower.EndsWith("irse", StringComparison.Ordinal))
            {
                return "verb";
            }

            return "noun";
        }

        return "phrase";
    }
}
