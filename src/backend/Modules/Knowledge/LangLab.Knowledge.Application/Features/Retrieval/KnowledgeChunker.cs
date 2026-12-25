using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public sealed partial class KnowledgeChunker(ITokenCounter? tokenCounter = null)
{
    private const int EstimatedCharactersPerToken = 4;
    private const int MaxChunkTokens = 220;
    private const int OverlapTokens = 30;
    private const int MaxChunksPerLesson = 24;

    public static string Fingerprint(string language, string title, string part) =>
        ComputeSha256($"{language}|{title}|{part}");

    /// <summary>
    /// Splits lesson content on paragraph/section boundaries first, then sentence boundaries,
    /// capping each chunk at <see cref="MaxChunkTokens"/> with clean trailing sentence/word overlap.
    /// </summary>
    public List<string> SplitIntoChunks(string text)
    {
        var raw = (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (raw.Length == 0)
        {
            return [];
        }

        if (CountTokens(raw) <= MaxChunkTokens)
        {
            return [MultiWhitespaceRegex().Replace(raw, " ")];
        }

        // 1. Split into paragraphs, then subdivide overly long paragraphs into sentences
        var units = new List<string>();
        foreach (var paragraph in ParagraphSplitRegex().Split(raw))
        {
            var cleaned = MultiWhitespaceRegex().Replace(paragraph.Trim(), " ");
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                continue;
            }

            if (CountTokens(cleaned) <= MaxChunkTokens)
            {
                units.Add(cleaned);
                continue;
            }

            foreach (var sentence in SentenceSplitRegex().Split(cleaned))
            {
                var trimmedSentence = sentence.Trim();
                if (string.IsNullOrWhiteSpace(trimmedSentence))
                {
                    continue;
                }

                if (CountTokens(trimmedSentence) <= MaxChunkTokens)
                {
                    units.Add(trimmedSentence);
                }
                else
                {
                    units.AddRange(SplitOversizedUnitByWords(trimmedSentence));
                }
            }
        }

        if (units.Count == 0)
        {
            return [];
        }

        // 2. Pack units into token-capped chunks with clean boundary overlap
        var chunks = new List<string>();
        var current = new List<string>();
        var currentTokens = 0;

        foreach (var unit in units)
        {
            var unitTokens = CountTokens(unit);
            if (current.Count > 0 && currentTokens + unitTokens > MaxChunkTokens)
            {
                chunks.Add(string.Join(" ", current));
                if (chunks.Count >= MaxChunksPerLesson)
                {
                    break;
                }

                // Retain trailing units within OverlapTokens for cross-boundary continuity
                var overlap = new List<string>();
                var overlapCount = 0;
                for (var i = current.Count - 1; i >= 0; i--)
                {
                    var t = CountTokens(current[i]);
                    if (overlapCount + t > OverlapTokens)
                    {
                        break;
                    }
                    overlap.Insert(0, current[i]);
                    overlapCount += t;
                }

                current = overlap;
                currentTokens = overlapCount;
            }

            current.Add(unit);
            currentTokens += unitTokens;
        }

        if (current.Count > 0 && chunks.Count < MaxChunksPerLesson)
        {
            var finalChunk = string.Join(" ", current);
            if (chunks.Count == 0 || !string.Equals(chunks[^1], finalChunk, StringComparison.Ordinal))
            {
                chunks.Add(finalChunk);
            }
        }

        return chunks.Distinct(StringComparer.Ordinal).ToList();
    }

    private IEnumerable<string> SplitOversizedUnitByWords(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var buf = new List<string>();
        var tokens = 0;
        foreach (var word in words)
        {
            var wt = Math.Max(1, CountTokens(word));
            if (buf.Count > 0 && tokens + wt > MaxChunkTokens)
            {
                yield return string.Join(" ", buf);
                buf.Clear();
                tokens = 0;
            }
            buf.Add(word);
            tokens += wt;
        }
        if (buf.Count > 0)
        {
            yield return string.Join(" ", buf);
        }
    }

    private int CountTokens(string text) =>
        tokenCounter is not null
            ? tokenCounter.CountTokens(text)
            : Math.Max(1, (text.Length + EstimatedCharactersPerToken - 1) / EstimatedCharactersPerToken);

    private static string ComputeSha256(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();

    [GeneratedRegex(@"\n{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex ParagraphSplitRegex();

    [GeneratedRegex(@"(?<=[\.\!\?])\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceSplitRegex();
}
