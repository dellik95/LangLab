namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiProviderOptions
{
    public const string DefaultAzureManagementApiVersion = "2024-10-01";

    public string Endpoint { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string? ApiKey { get; set; }
    public string? Region { get; set; }
    public string EmbeddingModel { get; set; } = string.Empty;
    public int EmbeddingDimensions { get; set; }
    public string? SubscriptionId { get; set; }
    public string? ResourceGroup { get; set; }
    public string? AccountName { get; set; }
    public string? ManagementApiVersion { get; set; }

    public bool HasAzureManagementConfig =>
        !string.IsNullOrWhiteSpace(SubscriptionId) &&
        !string.IsNullOrWhiteSpace(ResourceGroup) &&
        !string.IsNullOrWhiteSpace(AccountName);

    public string EffectiveManagementApiVersion =>
        string.IsNullOrWhiteSpace(ManagementApiVersion)
            ? DefaultAzureManagementApiVersion
            : ManagementApiVersion.Trim();
}
