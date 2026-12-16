using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Translation.TranslationGeneration;

namespace LangLab.Ai.Application.Translation;

/// <summary>Tracks one request. A replica processes its own inputs before waiting for other results.</summary>
internal sealed class TranslationBatch(Guid userId, Guid owner, string traceId,
    ITranslationStore store, TranslationGeneration generation)
{
    private readonly Dictionary<string, Outcome<TranslationEntry>> resolved = [];
    private readonly HashSet<string> reused = [];
    private readonly Dictionary<string, GenerationTicket> owned = [];

    public Outcome<TranslationEntry> Result(string key) => resolved[key];
    public bool WasReused(string key) => !reused.Add(key);

    public async Task ResolveAsync(Dictionary<string, TranslateTextRequest> remaining, CancellationToken ct)
    {
        var delay = GenerationTicket.InitialProbeDelay;
        while (remaining.Count > 0)
        {
            try
            {
                await ReadOrStartAsync(remaining, ct);
                var inputs = remaining.Where(pair => owned.ContainsKey(pair.Key)).Select(pair => pair.Value).ToArray();
                if (inputs.Length > 0) await GenerateAsync(inputs, remaining, ct);
            }
            finally
            {
                foreach (var ticket in owned.Values) await store.AbandonAsync(ticket);
                owned.Clear();
            }
            if (remaining.Count == 0) return;
            await Task.Delay(delay, ct);
            delay = GenerationTicket.NextProbeDelay(delay);
        }
    }

    private async Task ReadOrStartAsync(Dictionary<string, TranslateTextRequest> remaining, CancellationToken ct)
    {
        foreach (var key in remaining.Keys.ToArray())
        {
            ct.ThrowIfCancellationRequested();
            var entry = await store.FindAsync(owner, key, ct);
            if (entry is null)
            {
                if (await store.TryStartAsync(owner, key, ct) is not { } ticket) continue;
                owned.Add(key, ticket);
                // Close the race between the first read and a previous worker's commit.
                entry = await store.FindAsync(owner, key, ct);
            }
            if (entry is null) continue;
            resolved[key] = entry;
            reused.Add(key);
            remaining.Remove(key);
        }
    }

    private async Task GenerateAsync(TranslateTextRequest[] inputs,
        Dictionary<string, TranslateTextRequest> remaining, CancellationToken ct)
    {
        await foreach (var (input, outcome) in generation.GenerateMissingAsync(userId, owner, inputs, traceId, null, ct))
        {
            var key = Key(input);
            if (outcome.Value is TranslationEntry entry)
            {
                if (!await store.TryPublishAsync(owned[key], entry, ct)) continue;
                owned.Remove(key);
                store.Remember(owner, key, entry);
            }
            resolved[key] = outcome;
            remaining.Remove(key);
        }
    }
}
