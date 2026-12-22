using Pulumi;
using Pulumi.Docker.Inputs;

namespace LangLab.Infrastructure.Docker;

internal sealed class LocalDockerSettings
{
    internal string Prefix { get; } = $"langlab-{Deployment.Instance.StackName}";
    internal string? ExistingVolumePrefix { get; } = Read("LANGLAB_EXISTING_VOLUME_PREFIX");
    internal int SqlPort { get; } = Port("LANGLAB_SQL_PORT", 14333);
    internal int RedisPort { get; } = Port("LANGLAB_REDIS_PORT", 63799);
    internal int AzuritePort { get; } = Port("LANGLAB_AZURITE_PORT", 10000);
    internal int MailpitSmtpPort { get; } = Port("LANGLAB_MAILPIT_SMTP_PORT", 1025);
    internal int MailpitUiPort { get; } = Port("LANGLAB_MAILPIT_UI_PORT", 8025);
    internal int TtsPort { get; } = Port("LANGLAB_TTS_PORT", 5055);
    internal int OllamaPort { get; } = Port("LANGLAB_OLLAMA_PORT", 11434);
    internal int AppPort { get; } = Port("LANGLAB_API_PORT", 5080);
    internal string OllamaChatModel => Read("LANGLAB_OLLAMA_CHAT_MODEL") ?? "hf.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF:Q4_K_M";
    internal string OllamaEmbeddingModel => Read("LANGLAB_OLLAMA_EMBEDDING_MODEL") ?? "hf.co/nomic-ai/nomic-embed-text-v1.5-GGUF:Q4_K_M";
    internal string TtsPreloadVoices => Read("LANGLAB_TTS_PRELOAD_VOICES") ?? "es_ES-davefx-medium es_ES-sharvard-medium";
    internal string OllamaThreads => Read("LANGLAB_OLLAMA_NUM_THREAD") ?? "6";
    internal Output<string> SqlSaPassword => Secret("LANGLAB_SQL_SA_PASSWORD");
    internal Output<string> JwtSigningKey => Secret("Jwt__SigningKey");
    internal Output<string> TtsApiKey => Secret("LANGLAB_TTS_API_KEY");
    internal string BootstrapAdminEmail => Required("BootstrapAdmin__Email");
    internal Output<string> BootstrapAdminPassword => Secret("BootstrapAdmin__Password");
    internal string BootstrapAdminDisplayName => Read("BootstrapAdmin__DisplayName") ?? "LangLab Administrator";
    internal bool ImportContent => bool.Parse(Read("LANGLAB_IMPORT_CONTENT") ?? "false");

    internal static string? Read(string key) =>
        Environment.GetEnvironmentVariable(key) is { Length: > 0 } value ? value : null;

    internal static string Required(string key) =>
        Read(key) ?? throw new InvalidOperationException($"Missing local setting {key}. Run infrastructure/local/up.ps1.");

    private static Output<string> Secret(string key) => Output.CreateSecret(Required(key));

    private static int Port(string key, int fallback) => Read(key) switch
    {
        null => fallback,
        var text when int.TryParse(text, out var port) && port is > 0 and <= 65535 => port,
        _ => throw new InvalidOperationException($"Invalid port setting {key}.")
    };

    internal static InputList<ContainerUploadArgs> ServiceSecrets()
    {
        var uploads = new InputList<ContainerUploadArgs>();
        var directory = Required("LANGLAB_SECRETS_DIR");
        string[] names =
        [
            "Oidc__Google__ClientId", "Oidc__Google__ClientSecret",
            "Translation__Google__Project", "Translation__Google__ServiceAccountJson",
            "Billing__Stripe__PublishableKey", "Billing__Stripe__SecretKey", "Billing__Stripe__WebhookSecret",
            "AI__AzureAI__ApiKey", "AI__OpenAI__ApiKey", "AI__Ollama__ApiKey"
        ];
        foreach (var name in names)
        {
            var path = Path.Combine(directory, name);
            if (!File.Exists(path)) continue;
            var content = File.ReadAllText(path).Trim();
            if (content.Length == 0) continue;
            uploads.Add(new ContainerUploadArgs
            {
                File = $"/run/secrets/{name}", Content = Output.CreateSecret(content), Permissions = "0400"
            });
        }
        return uploads;
    }
}
