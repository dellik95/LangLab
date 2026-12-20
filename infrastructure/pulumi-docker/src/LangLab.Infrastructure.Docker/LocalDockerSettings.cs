using Pulumi;

namespace LangLab.Infrastructure.Docker;

public sealed class LocalDockerSettings(Config config)
{
    public string Prefix => config.Get("prefix") ?? "langlab-pulumi";
    public int SqlPort => config.GetInt32("sqlPort") ?? 14334;
    public int RedisPort => config.GetInt32("redisPort") ?? 63800;
    public int AzuritePort => config.GetInt32("azuritePort") ?? 10001;
    public int MailpitSmtpPort => config.GetInt32("mailpitSmtpPort") ?? 1026;
    public int MailpitUiPort => config.GetInt32("mailpitUiPort") ?? 8026;
    public int TtsPort => config.GetInt32("ttsPort") ?? 5056;
    public int OllamaPort => config.GetInt32("ollamaPort") ?? 11435;
    public int AppPort => config.GetInt32("appPort") ?? 5081;

    public bool EnableTts => config.GetBoolean("enableTts") ?? true;
    public bool EnableOllama => config.GetBoolean("enableOllama") ?? true;
    public bool EnableFullApp => config.GetBoolean("enableFullApp") ?? true;

    public string OllamaChatModel => config.Get("ollamaChatModel") ?? "hf.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF:Q4_K_M";
    public string OllamaEmbeddingModel => config.Get("ollamaEmbeddingModel") ?? "hf.co/nomic-ai/nomic-embed-text-v1.5-GGUF:Q4_K_M";
    public string TtsPreloadVoices => config.Get("ttsPreloadVoices") ?? "es_ES-davefx-medium es_ES-sharvard-medium";

    public Output<string> SqlSaPassword =>
        config.GetSecret("sqlSaPassword") ?? Output.Create("LangLab_Dev_Pass123!");

    public Output<string> JwtSigningKey =>
        config.GetSecret("jwtSigningKey") ?? Output.Create("LangLab_Local_Development_Signing_Key_Must_Be_At_Least_32_Bytes_Long!");

    public Output<string> TtsApiKey =>
        config.GetSecret("ttsApiKey") ?? Output.Create("langlab-local-tts-dev-key");

    public string BootstrapAdminEmail => config.Get("bootstrapAdminEmail") ?? "admin@langlab.local";

    public Output<string> BootstrapAdminPassword =>
        config.GetSecret("bootstrapAdminPassword") ?? Output.Create("Admin_Dev_Pass123!");

    public string BootstrapAdminDisplayName => config.Get("bootstrapAdminDisplayName") ?? "LangLab Administrator";

    // External service credentials — ALWAYS read from encrypted Pulumi stack secrets
    public Output<string>? GoogleOidcClientId =>
        config.GetSecret("googleOidcClientId") ?? config.GetSecret("googleClientId");
    public Output<string>? GoogleOidcClientSecret =>
        config.GetSecret("googleOidcClientSecret") ?? config.GetSecret("googleClientSecret");
    public string? GoogleTranslationProject => config.Get("googleTranslationProject");
    public Output<string>? GoogleTranslationServiceAccountJson =>
        config.GetSecret("googleTranslationServiceAccountJson");

    public string BillingProvider => config.Get("billingProvider") ?? (StripeSecretKey is not null ? "Stripe" : "Disabled");
    public string? StripePublishableKey => config.Get("stripePublishableKey");
    public Output<string>? StripeSecretKey => config.GetSecret("stripeSecretKey");
    public Output<string>? StripeWebhookSecret => config.GetSecret("stripeWebhookSecret");
}
