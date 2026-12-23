using Pulumi;
using Pulumi.Docker.Inputs;

namespace LangLab.Infrastructure.Docker;

internal sealed class LocalDockerSettings
{
    private readonly Config config = new();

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
    internal Output<string> SqlSaPassword => config.RequireSecret("sqlSaPassword");
    internal Output<string> JwtSigningKey => config.RequireSecret("jwtSigningKey");
    internal Output<string> TtsApiKey => config.RequireSecret("ttsApiKey");
    internal string BootstrapAdminEmail => Required("BootstrapAdmin__Email");
    internal Output<string> BootstrapAdminPassword => config.RequireSecret("bootstrapAdminPassword");
    internal string BootstrapAdminDisplayName => Read("BootstrapAdmin__DisplayName") ?? "LangLab Administrator";
    internal bool SpeechAnalysis => bool.Parse(Read("LANGLAB_SPEECH_ANALYSIS") ?? "true");
    internal bool StripeListener => bool.Parse(Read("LANGLAB_STRIPE_LISTENER") ?? "false");

    internal InputList<ContainerUploadArgs> ListenerSecrets()
    {
        if (!string.Equals(Read("Billing__Provider"), "Stripe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Stripe listener requires the Stripe billing provider.");
        var key = config.RequireSecret("stripeSecretKey").Apply(value =>
            value.StartsWith("sk_test_", StringComparison.Ordinal) || value.StartsWith("rk_test_", StringComparison.Ordinal)
                ? value : throw new InvalidOperationException("The listener requires a Stripe Sandbox API key."));
        return new InputList<ContainerUploadArgs>
        {
            new ContainerUploadArgs { File = "/run/secrets/api", Content = key, Permissions = "0400" },
            new ContainerUploadArgs { File = "/run/secrets/signing", Content = config.RequireSecret("stripeWebhookSecret"), Permissions = "0400" }
        };
    }

    internal bool ImportContent => bool.Parse(Read("LANGLAB_IMPORT_CONTENT") ?? "false");

    internal static string? Read(string key) =>
        Environment.GetEnvironmentVariable(key) is { Length: > 0 } value ? value : null;

    internal static string Required(string key) =>
        Read(key) ?? throw new InvalidOperationException($"Missing local setting {key}. Run ./deploy.ps1 desktop.");

    private static int Port(string key, int fallback) => Read(key) switch
    {
        null => fallback,
        var text when int.TryParse(text, out var port) && port is > 0 and <= 65535 => port,
        _ => throw new InvalidOperationException($"Invalid port setting {key}.")
    };

    internal InputList<ContainerUploadArgs> ServiceSecrets()
    {
        var uploads = new InputList<ContainerUploadArgs>();
        Add("googleOidcClientId", "Oidc__Google__ClientId");
        Add("googleOidcClientSecret", "Oidc__Google__ClientSecret");
        Add("googleTranslationProject", "Translation__Google__Project");
        Add("googleTranslationServiceAccountJson", "Translation__Google__ServiceAccountJson");
        Add("azureTranslationKey", "Translation__Azure__Key");
        Add("azureTranslationRegion", "Translation__Azure__Region");
        Add("stripePublishableKey", "Billing__Stripe__PublishableKey");
        Add("stripeSecretKey", "Billing__Stripe__SecretKey");
        Add("stripeWebhookSecret", "Billing__Stripe__WebhookSecret");
        if (UsesProvider("AzureAI")) Add("azureOpenAiApiKey", "AI__AzureAI__ApiKey");
        if (UsesProvider("OpenAI")) Add("openAiApiKey", "AI__OpenAI__ApiKey");
        if (UsesProvider("Ollama")) Add("ollamaApiKey", "AI__Ollama__ApiKey");
        return uploads;

        void Add(string key, string file)
        {
            if (config.GetSecret(key) is not { } value) return;
            uploads.Add(new ContainerUploadArgs
            {
                File = $"/run/secrets/{file}", Content = value, Permissions = "0400"
            });
        }
    }

    internal string ChatProvider { get; } = Read("AI__Provider") ?? "Ollama";
    internal string EmbeddingProvider { get; } = Read("AI__EmbeddingProvider") ?? "Ollama";

    private bool UsesProvider(string name) =>
        ChatProvider.Equals(name, StringComparison.OrdinalIgnoreCase) ||
        EmbeddingProvider.Equals(name, StringComparison.OrdinalIgnoreCase);
}
