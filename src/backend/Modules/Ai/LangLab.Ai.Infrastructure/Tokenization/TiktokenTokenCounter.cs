using LangLab.BuildingBlocks.Application.Abstractions;
using System.Collections.Concurrent;
using LangLab.Ai.Application.Common.Abstractions;
using Microsoft.ML.Tokenizers;

namespace LangLab.Ai.Infrastructure.Tokenization;

/// <summary>
/// Thread-safe BPE token counter using official Microsoft.ML.Tokenizers.
/// Resolves and caches model-appropriate tokenizers (defaulting to o200k_base when
/// a model-specific tokenizer is unavailable).
/// </summary>
public sealed class TiktokenTokenCounter : ITokenCounter
{
    private readonly TiktokenTokenizer _defaultTokenizer = TiktokenTokenizer.CreateForEncoding("o200k_base");
    private readonly ConcurrentDictionary<string, TiktokenTokenizer> _modelTokenizers = new(StringComparer.OrdinalIgnoreCase);

    public int CountTokens(string? text) => CountTokensCore(_defaultTokenizer, text);

    public int CountTokens(params string?[] parts) => CountPartsCore(_defaultTokenizer, parts);

    public int CountTokensForModel(string? modelName, params string?[] parts)
    {
        var tokenizer = ResolveTokenizer(modelName);
        return CountPartsCore(tokenizer, parts);
    }

    private TiktokenTokenizer ResolveTokenizer(string? modelName)
    {
        if (string.IsNullOrWhiteSpace(modelName))
        {
            return _defaultTokenizer;
        }

        var normalized = modelName.Trim();
        return _modelTokenizers.GetOrAdd(normalized, key =>
        {
            try
            {
                return TiktokenTokenizer.CreateForModel(key);
            }
            catch
            {
                // Local/custom aliases (e.g. langlab-chat, Qwen2.5, Azure custom deployments) fall back cleanly to o200k_base.
                return _defaultTokenizer;
            }
        });
    }

    private static int CountTokensCore(TiktokenTokenizer tokenizer, string? text) =>
        string.IsNullOrEmpty(text) ? 0 : tokenizer.CountTokens(text);

    private static int CountPartsCore(TiktokenTokenizer tokenizer, string?[] parts)
    {
        var total = 0;
        foreach (var part in parts)
        {
            if (!string.IsNullOrEmpty(part))
            {
                total += tokenizer.CountTokens(part);
            }
        }

        return total;
    }
}
