namespace LangLab.BuildingBlocks.Application.Abstractions;

/// <summary>
/// Counts model tokens using a real BPE tokenizer (e.g. o200k_base via Microsoft.ML.Tokenizers)
/// for prompt budgeting, chunk sizing, and usage fallback accounting.
/// </summary>
public interface ITokenCounter
{
    int CountTokens(string? text);
    int CountTokens(params string?[] parts);

    /// <summary>
    /// Counts tokens using the tokenizer matching <paramref name="modelName"/> when available,
    /// falling back to the default BPE encoding otherwise.
    /// </summary>
    int CountTokensForModel(string? modelName, params string?[] parts) => CountTokens(parts);
}
