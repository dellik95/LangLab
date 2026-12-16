using System.Text.Json;

namespace LangLab.Billing.Application;

public interface IStripeEventSource
{
    /// <summary>Retrieve an event by its provider-issued ID. A missing event cannot be retried.</summary>
    Task<JsonElement?> RetrieveAsync(string eventId, CancellationToken ct);
}
