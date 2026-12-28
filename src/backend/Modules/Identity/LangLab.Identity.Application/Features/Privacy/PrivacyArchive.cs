using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using LangLab.Identity.Contracts.Privacy;

namespace LangLab.Identity.Application.Features.Privacy;

internal static class PrivacyArchive
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // The persistent export is a JSON string. Release each module graph before loading the next one.
    internal static async Task<string> BuildAsync(Guid userId, DateTimeOffset nowUtc, DataRetentionPolicyOptions policy,
        IEnumerable<IDataRetentionHandler> handlers, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = ExportJsonOptions.WriteIndented,
            Encoder = ExportJsonOptions.Encoder
        });
        writer.WriteStartObject();
        writer.WriteString("schemaVersion", "1.0");
        writer.WriteString("exportedAtUtc", nowUtc);
        writer.WriteString("ownerId", userId);
        writer.WriteStartObject("retentionPolicyDays");
        writer.WriteNumber("aiTranslationHistory", policy.AiTranslationHistoryDays);
        writer.WriteNumber("pronunciationAudio", policy.PronunciationAudioDays);
        writer.WriteNumber("dataExportArchive", policy.DataExportArchiveDays);
        writer.WriteNumber("expiredAuthTokensGrace", policy.ExpiredAuthTokensGraceDays);
        writer.WriteNumber("securityAuditLogs", policy.SecurityAuditLogDays);
        writer.WriteEndObject();

        writer.WriteStartObject("modules");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var handler in handlers)
        {
            ct.ThrowIfCancellationRequested();
            var section = await handler.ExportUserDataAsync(userId, ct);
            if (!names.Add(section.ModuleName)) throw new InvalidOperationException("Duplicate privacy export module.");
            writer.WritePropertyName(section.ModuleName);
            JsonSerializer.Serialize(writer, section.Data, ExportJsonOptions);
        }
        writer.WriteEndObject();
        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
    }
}
