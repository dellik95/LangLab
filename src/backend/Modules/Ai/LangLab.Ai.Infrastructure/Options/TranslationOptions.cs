namespace LangLab.Ai.Infrastructure.Options;

public sealed class TranslationOptions
{
    public const string SectionName = "Translation";
    public long MonthlyCharacterLimit { get; set; } = 500_000;
    public int CacheSeconds { get; set; } = 600;
    public AzureTranslationOptions Azure { get; set; } = new();
    public GoogleTranslationOptions Google { get; set; } = new();
}

public sealed class AzureTranslationOptions
{
    public string[] Directions { get; set; } = [];
    public string? Key { get; set; }
    public string? Region { get; set; }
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
