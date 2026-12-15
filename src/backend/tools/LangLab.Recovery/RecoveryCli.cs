using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;

namespace LangLab.Recovery;

internal static class RecoveryCli
{
    private const string ConnectionVariable = "ConnectionStrings__DefaultConnection";
    private const string Apply = "--apply";
    private const string Report = "report";
    private const string ReportResource = "ConsistencyReport.sql";
    private const int InvalidArguments = 2;
    private const int ReviewRequired = 3;
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args is ["--help"])
        {
            Console.WriteLine("report | Learning <user-id> <language> | Quota <quota-id> | Billing <user-id> | Deletion <request-id>");
            Console.WriteLine("Preview by default. Append --apply <confirmation> to execute a reviewed repair.");
            return args.Length == 0 ? InvalidArguments : 0;
        }
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connection))
        {
            Console.Error.WriteLine($"Set {ConnectionVariable} for the selected database.");
            return InvalidArguments;
        }
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
        try
        {
            if (args is [Report])
            {
                await ReportAsync(connection, stop.Token);
                return 0;
            }

            var applyIndex = Array.IndexOf(args, Apply);
            var input = applyIndex < 0 ? args : args[..applyIndex];
            if (input.Length is < 2 or > 3 || !Enum.GetNames<RecoveryArea>().Contains(input[0], StringComparer.OrdinalIgnoreCase)
                || !Guid.TryParse(input[1], out var id) || id == Guid.Empty || applyIndex >= 0 && applyIndex != args.Length - 2)
                return InvalidArguments;

            var area = Enum.Parse<RecoveryArea>(input[0], ignoreCase: true);
            if ((area == RecoveryArea.Learning) != (input.Length == 3)) return InvalidArguments;
            var target = new RecoveryTarget(area, id, input.ElementAtOrDefault(2));
            var result = await new RecoveryRunner(connection).RunAsync(target, applyIndex < 0 ? null : args[^1], stop.Token);
            Console.WriteLine(JsonSerializer.Serialize(new { target, result }, Json));
            return result.Status is RecoveryStatus.NeedsReview or RecoveryStatus.Stale ? ReviewRequired : 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Recovery interrupted ({ex.GetType().Name}). Rerun the report before retrying.");
            return 1;
        }
    }

    private static async Task ReportAsync(string connection, CancellationToken ct)
    {
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync(ct);
        using var resource = new StreamReader(typeof(RecoveryCli).Assembly.GetManifestResourceStream(ReportResource)!);
        await using var command = sql.CreateCommand();
        command.CommandText = await resource.ReadToEndAsync(ct);
        await using var rows = await command.ExecuteReaderAsync(ct);
        do
        {
            var fields = Enumerable.Range(0, rows.FieldCount).Select(rows.GetName).ToArray();
            while (await rows.ReadAsync(ct))
            {
                var values = fields.ToDictionary(name => name, name => rows[name] is DBNull ? null : rows[name]);
                Console.WriteLine(JsonSerializer.Serialize(values, Json));
            }
        } while (await rows.NextResultAsync(ct));
    }
}
