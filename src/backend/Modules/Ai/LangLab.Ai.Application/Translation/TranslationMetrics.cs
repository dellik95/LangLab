using System.Diagnostics.Metrics;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Translation;

public static class TranslationMetrics
{
    private static readonly Meter Meter = new("LangLab.Translation");
    public static readonly Counter<long> Requests = Meter.CreateCounter<long>("langlab.translation.requests");
    public static readonly Counter<long> Fallback = Meter.CreateCounter<long>("langlab.translation.fallbacks");
    public static readonly Counter<long> Deduplicated = Meter.CreateCounter<long>("langlab.translation.deduplicated");
    private static readonly Counter<long> Hits = Meter.CreateCounter<long>("langlab.translation.hits");
    private static readonly Counter<double> Savings = Meter.CreateCounter<double>("langlab.translation.estimated_savings", "USD");
    public static void Lookup(string stage, TranslationEntry entry)
    {
        Savings.Add((double)entry.GenerationCostUsd, new KeyValuePair<string, object?>("provider", entry.Provider));
        Hits.Add(1, new KeyValuePair<string, object?>("stage", stage), new KeyValuePair<string, object?>("provider", entry.Provider));
    }
}
