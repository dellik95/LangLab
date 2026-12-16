namespace LangLab.Ai.Domain.Entities;

public sealed class TranslationProviderSettings
{
    public required string Name { get; init; }
    public Guid AdmissionRevision { get; private set; }
    public void AdvanceRevision() => AdmissionRevision = Guid.CreateVersion7();
    public bool Enabled { get; set; } = true;
    public bool AllowFallback { get; set; } = true;
    public string Endpoint { get; set; } = "";
    public int Priority { get; set; }
    public int TimeoutSeconds { get; set; } = 15;
    public int RetryCount { get; set; }
    public int RequestsPerMinute { get; set; }
    public int CircuitFailures { get; set; } = 5;
    public int CircuitSeconds { get; set; } = 30;
    public string Languages { get; set; } = "uk,en,es";
    public string Region { get; set; } = "";
    public long MonthlyCharacterLimit { get; set; }
    public decimal PricePerMillion { get; set; }
}
