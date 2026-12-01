namespace LangLab.Api.Constants;

public static class ApiRoutes
{
    public const string HealthLive = "/health/live";
    public const string HealthReady = "/health/ready";
    public const string ApiPrefix = "/api";
}

public static class ApiTags
{
    public const string Health = "Health";
}

public static class HealthStatusValues
{
    public const string Healthy = "Healthy";
    public const string Unhealthy = "Unhealthy";
}
