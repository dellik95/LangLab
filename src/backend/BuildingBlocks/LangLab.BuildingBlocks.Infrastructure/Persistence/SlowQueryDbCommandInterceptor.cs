using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using LangLab.BuildingBlocks.Infrastructure.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

public sealed class SlowQueryDbCommandInterceptor(ILogger<SlowQueryDbCommandInterceptor> logger) : DbCommandInterceptor
{
    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
    {
        if (eventData.Duration.TotalMilliseconds <= InfrastructureDefaults.SlowQueryThresholdMs)
        {
            return;
        }

        logger.LogWarning(
            "Slow SQL query detected ({DurationMs:F1} ms) traceId={TraceId} context={ContextName} commandType={CommandType}",
            eventData.Duration.TotalMilliseconds,
            Activity.Current?.TraceId.ToString() ?? InfrastructureDefaults.UnknownTraceId,
            eventData.Context?.GetType().Name ?? InfrastructureDefaults.UnknownContextName,
            command.CommandType);
    }
}
