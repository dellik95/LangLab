using LangLab.Translation.Application.Features.Translation;

namespace LangLab.Translation.Infrastructure.Options;

public sealed class TranslationOptions : ITranslationExecutionOptions
{
    public const string SectionName = "Translation";
    public long MonthlyCharacterLimit { get; set; } = 500_000;
    public int CacheSeconds { get; set; } = 600;
    public int InteractiveNmtBudgetSeconds { get; set; } = 10;
    public int InteractiveNmtAttemptTimeoutSeconds { get; set; } = 4;
    public int MaxNmtAttemptsPerProvider { get; set; } = 2;
    public int AiBudgetSeconds { get; set; } = 30;
    public int TicketWaitMaxSeconds { get; set; } = 6;
    public int AttemptRecoveryCutoffSeconds { get; set; } = 120;
    public AzureTranslationOptions Azure { get; set; } = new();
    public GoogleTranslationOptions Google { get; set; } = new();
}

public sealed class AzureTranslationOptions
{
    public const string DefaultEuRegion = "westeurope";
    public string[] Directions { get; set; } = [];
    public string? Key { get; set; }
    public string? Region { get; set; } = DefaultEuRegion;
}

public sealed class GoogleTranslationOptions
{
    public const string EuLocation = "europe-west1";
    public string[] Directions { get; set; } = [];
    public bool UseApplicationDefaultCredentials { get; set; }
    public string? Project { get; set; }
    public string? ServiceAccountJson { get; set; }
    public string Location { get; set; } = EuLocation;
}
