namespace LangLab.Content.Domain.Normalization;

public sealed class LanguageNormalizerRegistry
{
    private readonly Dictionary<string, ITextNormalizer> _normalizers;
    private readonly ITextNormalizer _fallback = new DefaultTextNormalizer();

    public LanguageNormalizerRegistry(IEnumerable<ITextNormalizer> normalizers)
    {
        _normalizers = new Dictionary<string, ITextNormalizer>(StringComparer.OrdinalIgnoreCase);
        foreach (var normalizer in normalizers)
        {
            if (!string.IsNullOrWhiteSpace(normalizer.LanguageCode))
            {
                _normalizers[normalizer.LanguageCode.Trim()] = normalizer;
            }
        }
    }

    public static LanguageNormalizerRegistry CreateDefault() =>
        new([new SpanishTextNormalizer()]);

    public ITextNormalizer Resolve(string? targetLanguage)
    {
        if (!string.IsNullOrWhiteSpace(targetLanguage) &&
            _normalizers.TryGetValue(targetLanguage.Trim(), out var matched))
        {
            return matched;
        }

        return _fallback;
    }
}
