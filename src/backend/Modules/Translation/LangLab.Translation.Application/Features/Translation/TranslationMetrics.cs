using System.Diagnostics.Metrics;
using LangLab.Translation.Domain.Entities;

namespace LangLab.Translation.Application.Features.Translation;

public static class TranslationMetrics
{
    private static readonly Meter Meter = new("LangLab.Translation");
    public static readonly Counter<long> Requests = Meter.CreateCounter<long>("langlab.translation.requests");
    public static readonly Counter<long> Fallback = Meter.CreateCounter<long>("langlab.translation.fallbacks");
    public static readonly Counter<long> Deduplicated = Meter.CreateCounter<long>("langlab.translation.deduplicated");
    public static readonly Counter<long> Attempts = Meter.CreateCounter<long>("langlab.translation.attempts");
    public static readonly Counter<long> PreSendRejections = Meter.CreateCounter<long>("langlab.translation.pre_send_rejections");
    public static readonly Counter<long> PartialResults = Meter.CreateCounter<long>("langlab.translation.partial_results");
    public static readonly Counter<long> UncertainCosts = Meter.CreateCounter<long>("langlab.translation.uncertain_costs");
    private static readonly Counter<long> Hits = Meter.CreateCounter<long>("langlab.translation.hits");
    private static readonly Counter<double> Savings = Meter.CreateCounter<double>("langlab.translation.estimated_savings", "USD");
    private static readonly Counter<double> AttemptCost = Meter.CreateCounter<double>("langlab.translation.attempt_cost_usd", "USD");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("langlab.translation.duration_ms", "ms");
    private static readonly Histogram<double> TicketWait = Meter.CreateHistogram<double>("langlab.translation.ticket_wait_ms", "ms");

    public static void Lookup(string stage, TranslationEntry entry)
    {
        Savings.Add((double)entry.GenerationCostUsd, new KeyValuePair<string, object?>("provider", entry.Provider));
        Hits.Add(1, new KeyValuePair<string, object?>("stage", stage), new KeyValuePair<string, object?>("provider", entry.Provider));
    }

    public static void RecordAttempt(string provider, string operation, string status, decimal costUsd, double durationMs)
    {
        Attempts.Add(1,
            new KeyValuePair<string, object?>("provider", provider),
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("status", status));
        if (costUsd > 0m)
        {
            AttemptCost.Add((double)costUsd,
                new KeyValuePair<string, object?>("provider", provider),
                new KeyValuePair<string, object?>("operation", operation),
                new KeyValuePair<string, object?>("status", status));
        }
        Duration.Record(Math.Max(0, durationMs),
            new KeyValuePair<string, object?>("provider", provider),
            new KeyValuePair<string, object?>("operation", operation),
            new KeyValuePair<string, object?>("outcome", status));
    }

    public static void RecordPreSendRejection(string reason, string operation) =>
        PreSendRejections.Add(1,
            new KeyValuePair<string, object?>("reason", reason),
            new KeyValuePair<string, object?>("operation", operation));

    public static void RecordPartialResult(string provider, string operation) =>
        PartialResults.Add(1,
            new KeyValuePair<string, object?>("provider", provider),
            new KeyValuePair<string, object?>("operation", operation));

    public static void RecordUncertainCost(string provider, string operation) =>
        UncertainCosts.Add(1,
            new KeyValuePair<string, object?>("provider", provider),
            new KeyValuePair<string, object?>("operation", operation));

    public static void RecordTicketWait(double waitMs) =>
        TicketWait.Record(Math.Max(0, waitMs));
}
