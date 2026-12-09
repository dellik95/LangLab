namespace LangLab.BuildingBlocks.Infrastructure.Constants;

public static class InfrastructureDefaults
{
    public const string ServiceName = "LangLab.Api";
    public const double SlowQueryThresholdMs = 300.0;
    public const string UnknownTraceId = "none";
    public const string UnknownContextName = "unknown";
}

public static class ClaimTypeNames
{
    public const string Subject = "sub";
    public const string Email = "email";
}
