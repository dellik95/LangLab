using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Testcontainers.MsSql;

namespace LangLab.Api.Tests;

internal static class TestContainers
{
    internal const string CleanupLabelKey = "langlab.testcontainer";
    internal const string CleanupLabelValue = "true";

    internal static MsSqlContainer CreateSqlServer() =>
        new MsSqlBuilder(SqlServerTestImages.SqlServer2025)
            .WithAutoRemove(true)
            .WithCleanUp(true)
            .WithLabel(CleanupLabelKey, CleanupLabelValue)
            .Build();

    internal static IContainer CreateRedis() =>
        new ContainerBuilder("redis:7-alpine")
            .WithPortBinding(6379, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(6379))
            .WithAutoRemove(true)
            .WithCleanUp(true)
            .WithLabel(CleanupLabelKey, CleanupLabelValue)
            .Build();

    internal static IContainer CreateAzurite(string accountName, string accountKey) =>
        new ContainerBuilder("mcr.microsoft.com/azure-storage/azurite:3.35.0")
            .WithEnvironment("AZURITE_ACCOUNTS", $"{accountName}:{accountKey}")
            .WithPortBinding(10000, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(10000))
            .WithAutoRemove(true)
            .WithCleanUp(true)
            .WithLabel(CleanupLabelKey, CleanupLabelValue)
            .Build();
}
