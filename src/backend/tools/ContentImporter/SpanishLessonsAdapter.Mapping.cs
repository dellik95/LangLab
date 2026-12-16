using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.ContentImporter;

public sealed partial class SpanishLessonsAdapter
{
    private static HandbookPractice? BuildExplicitOrFallbackPractice(
        UnitPracticeEntry? explicitPractice,
        List<HandbookExample> examples)
    {
        var fallback = BuildPracticeFromExamples(examples);
        if (explicitPractice is null)
        {
            return fallback;
        }

        var words = explicitPractice.Words is { Count: > 0 }
            ? explicitPractice.Words.Select(NormalizeNfc).Where(w => !string.IsNullOrWhiteSpace(w)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : fallback?.Words.ToList() ?? [];

        var translations = explicitPractice.Translations is { Count: > 0 }
            ? explicitPractice.Translations
                .Select(MapPromptExercise)
                .Where(t => t is not null)
                .Cast<HandbookPromptExercise>()
                .ToList()
            : fallback?.Translations.ToList() ?? [];

        var gaps = explicitPractice.Gaps is { Count: > 0 }
            ? explicitPractice.Gaps
                .Select(MapPromptExercise)
                .Where(g => g is not null)
                .Cast<HandbookPromptExercise>()
                .ToList()
            : fallback?.Gaps.ToList() ?? [];

        if (words.Count == 0 && translations.Count == 0 && gaps.Count == 0)
        {
            return null;
        }

        return new HandbookPractice(words, translations, gaps);
    }

    private static HandbookPromptExercise? MapPromptExercise(PromptSolutionEntry entry)
    {
        var prompt = NormalizeNfc(entry.Prompt);
        var solution = NormalizeNfc(entry.Solution);
        if (string.IsNullOrWhiteSpace(prompt) || string.IsNullOrWhiteSpace(solution))
        {
            return null;
        }

        var hint = string.IsNullOrWhiteSpace(entry.Hint) ? null : NormalizeNfc(entry.Hint);
        var explanation = string.IsNullOrWhiteSpace(entry.Explanation) ? null : NormalizeNfc(entry.Explanation);
        var accepted = (entry.Accepted ?? [])
            .Select(NormalizeNfc)
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new HandbookPromptExercise(
            prompt,
            solution,
            hint,
            explanation,
            accepted.Count > 0 ? accepted : null);
    }

    private static HandbookPractice? BuildPracticeFromExamples(List<HandbookExample> examples)
    {
        if (examples.Count == 0)
        {
            return null;
        }

        var words = examples
            .Select(e => e.Target)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxGeneratedReadingWords)
            .ToList();

        var translations = examples
            .Where(e => !string.IsNullOrWhiteSpace(e.Translation) && e.Target.Length <= 65)
            .Take(MaxGeneratedTranslations)
            .Select(e => new HandbookPromptExercise(e.Translation, e.Target))
            .ToList();

        var gaps = new List<HandbookPromptExercise>();
        foreach (var ex in examples)
        {
            if (gaps.Count >= MaxGeneratedGaps)
            {
                break;
            }

            var tokens = ex.Target.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 3 || tokens.Length > 9)
            {
                continue;
            }

            // Pick a meaningful content word (length >= 3, not a stop-word) rather than blindly blanking token #1
            var candidateIndex = -1;
            for (var tIdx = 0; tIdx < tokens.Length; tIdx++)
            {
                var candidateClean = tokens[tIdx].Trim('.', ',', '!', '?', '¿', '¡', ';', ':');
                if (candidateClean.Length >= 3 && !GapStopWords.Contains(candidateClean))
                {
                    candidateIndex = tIdx;
                    if (tIdx >= 1) break;
                }
            }

            if (candidateIndex < 0)
            {
                continue;
            }

            var rawWord = tokens[candidateIndex];
            var cleanWord = rawWord.Trim('.', ',', '!', '?', '¿', '¡', ';', ':');
            if (cleanWord.Length < 2)
            {
                continue;
            }

            var blanked = string.Join(
                ' ',
                tokens.Select((tok, i) => i == candidateIndex ? tok.Replace(cleanWord, "___") : tok));
            gaps.Add(new HandbookPromptExercise($"{blanked} ({ex.Translation})", cleanWord));
        }

        return new HandbookPractice(words, translations, gaps);
    }

    private static List<HandbookBlock> MapBlocks(
        List<UnitBlockEntry>? rawBlocks,
        List<string> theoryFallback,
        List<string> examplesFallback)
    {
        var mapped = new List<HandbookBlock>();
        foreach (var block in rawBlocks ?? [])
        {
            var title = NormalizeNfc(block.Title);
            var notes = (block.Notes ?? [])
                .Select(NormalizeNfc)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToList();

            var tables = (block.Tables ?? [])
                .Where(t => t.Rows is { Count: > 0 })
                .Select(t => new HandbookTable(
                    (t.Headers ?? []).Select(NormalizeNfc).ToList(),
                    (t.Rows ?? []).Select(r => r.Select(NormalizeNfc).ToList()).ToList(),
                    t.ReadingColumns))
                .ToList();

            var examples = new List<HandbookExample>();
            foreach (var row in block.Examples ?? [])
            {
                if (row.Count == 0)
                {
                    continue;
                }

                var target = NormalizeNfc(row[0]);
                if (string.IsNullOrWhiteSpace(target))
                {
                    continue;
                }

                var translation = row.Count >= 2 ? NormalizeNfc(row[1]) : string.Empty;
                var phonetics = row.Count >= 3 ? NormalizeNfc(row[2]) : string.Empty;
                var ipa = row.Count >= 4 ? NormalizeNfc(row[3]) : string.Empty;
                examples.Add(new HandbookExample(
                    target,
                    translation,
                    string.IsNullOrWhiteSpace(phonetics) ? null : phonetics,
                    string.IsNullOrWhiteSpace(ipa) ? null : ipa));

                examplesFallback.Add(string.IsNullOrWhiteSpace(translation) ? target : $"{target} — {translation}");
            }

            var dialogue = (block.Dialogue ?? [])
                .Where(d => !string.IsNullOrWhiteSpace(d.Target))
                .Select(d => new HandbookDialogueLine(
                    NormalizeNfc(string.IsNullOrWhiteSpace(d.Speaker) ? "A" : d.Speaker),
                    NormalizeNfc(d.Target),
                    NormalizeNfc(d.Translation),
                    string.IsNullOrWhiteSpace(d.Note) ? null : NormalizeNfc(d.Note)))
                .ToList();

            foreach (var d in dialogue)
            {
                examplesFallback.Add(string.IsNullOrWhiteSpace(d.Translation)
                    ? $"{d.Speaker}: {d.Target}"
                    : $"{d.Speaker}: {d.Target} — {d.Translation}");
            }

            HandbookCallout? callout = null;
            if (block.Callout is not null && !string.IsNullOrWhiteSpace(block.Callout.Body))
            {
                var tone = (block.Callout.Tone ?? "tip").Trim().ToLowerInvariant() switch
                {
                    "culture" or "warning" or "grammar" => block.Callout.Tone!.Trim().ToLowerInvariant(),
                    _ => "tip"
                };
                callout = new HandbookCallout(tone, NormalizeNfc(block.Callout.Title), NormalizeNfc(block.Callout.Body));
            }

            HandbookMedia? media = null;
            if (block.Media is not null && !string.IsNullOrWhiteSpace(block.Media.Url))
            {
                var mediaUrl = NormalizeMediaUrl(block.Media.Url);
                if (!string.IsNullOrWhiteSpace(mediaUrl))
                {
                    var mediaKind = (block.Media.MediaKind ?? "image").Trim().ToLowerInvariant() switch
                    {
                        "audio" or "video" => block.Media.MediaKind!.Trim().ToLowerInvariant(),
                        _ => "image"
                    };
                    media = new HandbookMedia(
                        mediaKind,
                        mediaUrl,
                        string.IsNullOrWhiteSpace(block.Media.Caption) ? null : NormalizeNfc(block.Media.Caption),
                        string.IsNullOrWhiteSpace(block.Media.AltText) ? null : NormalizeNfc(block.Media.AltText));
                }
            }

            if (notes.Count > 0)
            {
                theoryFallback.Add(string.IsNullOrWhiteSpace(title)
                    ? string.Join("\n", notes)
                    : $"{title}\n{string.Join("\n", notes)}");
            }

            mapped.Add(new HandbookBlock(
                string.IsNullOrWhiteSpace(block.Kind) ? null : block.Kind.Trim(),
                title,
                notes,
                tables.Count > 0 ? tables : null,
                examples.Count > 0 ? examples : null,
                dialogue.Count > 0 ? dialogue : null,
                callout,
                media));
        }

        return mapped;
    }

    private static string? NormalizeMediaUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (trimmed.StartsWith('/') ||
            trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return $"/images/{trimmed.TrimStart('/')}";
    }

    private static HandbookQuizQuestion? MapQuestion(QuizQuestionEntry q)
    {
        var prompt = NormalizeNfc(q.Prompt);
        var options = (q.Options ?? []).Select(NormalizeNfc).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
        if (string.IsNullOrWhiteSpace(prompt) || options.Count < 2)
        {
            return null;
        }

        var safeAnswer = Math.Clamp(q.Answer, 0, options.Count - 1);
        return new HandbookQuizQuestion(prompt, options, safeAnswer, NormalizeNfc(q.Why));
    }
}
