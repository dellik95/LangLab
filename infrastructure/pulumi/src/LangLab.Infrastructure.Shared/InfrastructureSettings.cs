using Pulumi;

namespace LangLab.Infrastructure.Shared;

public sealed class InfrastructureSettings(Config config)
{
    public string Environment => config.Require("environment");
    public string Location => new Config("azure-native").Get("location") ?? "westeurope";
    public string SqlLocation => config.Get("sqlLocation") ?? Location;
    public string ContainerRegistryServer => config.Get("containerRegistryServer") ?? "ghcr.io/dellik95";
    public string ApiImageTag => config.Get("apiImageTag") ?? "latest";
    public bool EnableRedis => config.GetBoolean("enableRedis") ?? false;
    public bool EnableAcr => config.GetBoolean("enableAcr") ?? false;
    public bool EnableMonitoring => config.GetBoolean("enableMonitoring") ?? true;
    public bool RequireEmailVerification => config.GetBoolean("requireEmailVerification") ?? false;
    public bool SqlUseFreeOffer => config.GetBoolean("sqlUseFreeOffer") ?? true;
    public string SqlSkuName => config.Get("sqlSkuName") ?? "GP_S_Gen5";
    public int SqlAutoPauseDelayMinutes => config.GetInt32("sqlAutoPauseDelayMinutes") ?? 60;
    public int SqlBackupRetentionDays => config.GetInt32("sqlBackupRetentionDays") ?? (Environment == "prod" ? 35 : 7);
    public int BlobRetentionDays => config.GetInt32("blobRetentionDays") ?? (Environment == "prod" ? 30 : 7);
    public bool EnableDeletionLocks => config.GetBoolean("enableDeletionLocks") ?? (Environment == "prod");
    public int RedisCapacity => config.GetInt32("redisCapacity") ?? 0;
    public int MinReplicas => config.GetInt32("minReplicas") ?? 0;
    public int MaxReplicas => config.GetInt32("maxReplicas") ?? (Environment == "prod" ? 3 : 2);
    public double ApiCpu => config.GetDouble("apiCpu") ?? 0.25;
    public string ApiMemory => config.Get("apiMemory") ?? "0.5Gi";
    public double LogDailyQuotaGb => config.GetDouble("logDailyQuotaGb") ?? 0.1;
    public string AlertEmail => config.Get("alertEmail") ?? $"ops-{Environment}@langlab.local";
    public double SloErrorRateThresholdPercent => config.GetDouble("sloErrorRateThresholdPercent") ?? 1;
    public int SloP95LatencyMs => config.GetInt32("sloP95LatencyMs") ?? 1000;
    public string SqlAdminLogin => config.Get("sqlAdminLogin") ?? "langlabadmin";
    public string? SqlServerCustomName => config.Get("sqlServerName");
    public Output<string> SqlAdminPassword => config.RequireSecret("sqlAdminPassword");
    public Output<string> JwtSigningKey => config.RequireSecret("jwtSigningKey");
    public string AzureOpenAiEndpoint => config.Get("azureOpenAiEndpoint") ?? "";
    public string AzureOpenAiDeployment => config.Get("azureOpenAiDeployment") ?? "gpt-4.1-nano";
    public string AzureOpenAiRegion => config.Get("azureOpenAiRegion") ?? "swedencentral";
    public string? AzureOpenAiResourceId => config.Get("azureOpenAiResourceId");
    public Output<string>? AzureOpenAiApiKey => config.GetSecret("azureOpenAiApiKey");
    public string? PublicAppBaseUrl => config.Get("publicAppBaseUrl");
    public string NamePrefix => $"langlab-{Environment}";
    public string CompactPrefix => System.Text.RegularExpressions.Regex.Replace(NamePrefix, "[^a-zA-Z0-9]", "").ToLowerInvariant();
}
public sealed record SharedTranslator(string Name, string ResourceGroup, string Region);
