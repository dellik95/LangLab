using Pulumi;
using Pulumi.Docker;
using Pulumi.Docker.Inputs;

namespace LangLab.Infrastructure.Docker;

internal sealed class LocalDockerInfrastructure
{
    private readonly LocalDockerSettings settings = new();
    private readonly Network network;

    private LocalDockerInfrastructure()
    {
        network = new Network("network", new NetworkArgs { Name = $"{settings.Prefix}-net", Driver = "bridge" });
    }

    internal static IDictionary<string, object?> Deploy() => new LocalDockerInfrastructure().Run();

    private IDictionary<string, object?> Run()
    {
        var sql = Service("sqlserver", new ContainerArgs
        {
            Image = Image("SQL"), DestroyGraceSeconds = 120, Ports = { Port(1433, settings.SqlPort) },
            Volumes = { Storage("sql-data", "/var/opt/mssql") },
            Envs = { "ACCEPT_EULA=Y", "MSSQL_PID=Developer", settings.SqlSaPassword.Apply(p => $"MSSQL_SA_PASSWORD={p}") },
            Healthcheck = Health("CMD-SHELL", """SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b -Q "SELECT 1" """)
        });
        var redis = Service("redis", new ContainerArgs
        {
            Image = Image("REDIS"), Ports = { Port(6379, settings.RedisPort) },
            Command = { "redis-server", "--appendonly", "yes" },
            Volumes = { Storage("redis-data", "/data") }, Healthcheck = Health("CMD", "redis-cli", "ping")
        });
        var blobs = Service("azurite", new ContainerArgs
        {
            Image = Image("AZURITE"), Ports = { Port(10000, settings.AzuritePort) },
            Command = { "azurite-blob", "--blobHost", "0.0.0.0", "--location", "/data" },
            Volumes = { Storage("speech-blobs", "/data") },
            Healthcheck = Health("CMD", "node", "-e",
                "require('net').connect(10000,'127.0.0.1',()=>process.exit(0)).on('error',()=>process.exit(1))")
        });
        var mail = Service("mailpit", new ContainerArgs
        {
            Image = Image("MAILPIT"), Ports = { Port(1025, settings.MailpitSmtpPort), Port(8025, settings.MailpitUiPort) },
            Healthcheck = new ContainerHealthcheckArgs
            {
                Tests = { "CMD", "wget", "-qO-", "http://localhost:8025/livez" },
                Interval = "5s", StartInterval = "1s", StartPeriod = "15s", Timeout = "5s", Retries = 25
            }
        });
        var tts = Service("tts", new ContainerArgs
        {
            Image = Image("TTS"), Ports = { Port(5000, settings.TtsPort) },
            Volumes = { Storage("tts-models", "/data") },
            Envs = { settings.TtsApiKey.Apply(k => $"API_KEY={k}") },
            Healthcheck = Health("CMD", "python", "-c", "import urllib.request; urllib.request.urlopen('http://localhost:5000/healthz')")
        });
        var ollama = Service("ollama", new ContainerArgs
        {
            Image = Image("OLLAMA"), Ports = { Port(11434, settings.OllamaPort) },
            Volumes = { Storage("ollama-models", "/root/.ollama") },
            Envs = { "OLLAMA_KEEP_ALIVE=30m" }, Healthcheck = Health("CMD", "ollama", "list")
        });
        var voices = Job("tts-init", new ContainerArgs
        {
            Image = Image("CURL"), Entrypoints = { "/bin/sh", "-ec" }, Command = { PreloadVoices.ReplaceLineEndings("\n") },
            Envs = { settings.TtsApiKey.Apply(k => $"TTS_API_KEY={k}"), $"TTS_VOICES={settings.TtsPreloadVoices}" }
        }, tts);
        var models = Job("ollama-init", new ContainerArgs
        {
            Image = Image("OLLAMA"), Entrypoints = { "/bin/sh", "-ec" }, Command = { PrepareModels.ReplaceLineEndings("\n") },
            Envs =
            {
                "OLLAMA_HOST=http://ollama:11434", $"CHAT_MODEL={settings.OllamaChatModel}",
                $"EMBED_MODEL={settings.OllamaEmbeddingModel}", $"NUM_THREAD={settings.OllamaThreads}"
            }
        }, ollama);

        var database = settings.SqlSaPassword.Apply(p =>
            $"ConnectionStrings__DefaultConnection=Server=sqlserver,1433;Database=LangLab;User Id=sa;Password={p};TrustServerCertificate=True;Encrypt=False;");
        var migrated = Job("migrator", new ContainerArgs
        {
            Image = Image("MIGRATOR"),
            Envs =
            {
                database, $"BootstrapAdmin__Email={settings.BootstrapAdminEmail}",
                settings.BootstrapAdminPassword.Apply(p => $"BootstrapAdmin__Password={p}"),
                $"BootstrapAdmin__DisplayName={settings.BootstrapAdminDisplayName}"
            }
        }, sql);

        var prepared = settings.ImportContent
            ? Job("content-importer", new ContainerArgs
            {
                Image = migrated.Apply(_ => Image("IMPORTER")),
                Envs = { database, RedisConnection, CatalogPrefix }
            }, redis)
            : migrated;

        var dependencies = new List<Resource> { sql, redis, blobs, mail, tts, ollama };
        if (settings.SpeechAnalysis)
        {
            dependencies.Add(Service("speech-analysis", new ContainerArgs
            {
                Image = Image("SPEECH"),
                Envs =
                {
                    $"CPU_THREADS={LocalDockerSettings.Read("LANGLAB_SPEECH_THREADS") ?? "4"}",
                    $"MAX_AUDIO_SECONDS={LocalDockerSettings.Read("LANGLAB_SPEECH_MAX_SECONDS") ?? "60"}"
                },
                Healthcheck = Health("CMD", "python", "-c", "import urllib.request; urllib.request.urlopen('http://localhost:8000/health')")
            }));
        }

        var app = Service("app", new ContainerArgs
        {
            Image = Output.Tuple(prepared, voices, models).Apply(_ => Image("APP")),
            Envs = ApplicationEnvironment(database),
            Uploads = settings.ServiceSecrets(),
            Ports = { Port(8080, settings.AppPort) },
            Healthcheck = Health("CMD-SHELL",
                "bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080 && printf \"GET /health/ready HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\n\\r\\n\" >&3 && grep -q \"200 OK\" <&3'")
        }, dependencies.ToArray());

        if (settings.StripeListener)
        {
            Service("stripe-listener", new ContainerArgs
            {
                Image = Image("STRIPE"),
                Uploads = settings.ListenerSecrets(),
                Entrypoints = { "/bin/sh", "-ec" },
                Command = { ListenForPayments.ReplaceLineEndings("\n") },
                Healthcheck = Health("CMD", "test", "-f", "/tmp/ready")
            }, app);
        }

        return new Dictionary<string, object?>
        {
            ["appUrl"] = $"http://localhost:{settings.AppPort}",
            ["mailpitUiUrl"] = $"http://localhost:{settings.MailpitUiPort}",
            ["networkName"] = network.Name
        };
    }

    private const string AzuriteAccountKey =
        "Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==";

    private const string RedisConnection = "ConnectionStrings__Redis=redis:6379";
    private static string CatalogPrefix => $"CatalogCache__Prefix={LocalDockerSettings.Read("CatalogCache__Prefix") ?? "langlab:content:v2"}";

    private InputList<string> ApplicationEnvironment(Output<string> database)
    {
        var env = new InputList<string>
        {
            "ASPNETCORE_ENVIRONMENT=Development", "ASPNETCORE_URLS=http://+:8080",
            database, RedisConnection, CatalogPrefix,
            $"PublicApp__BaseUrl=http://localhost:{settings.AppPort}",
            "Smtp__Host=mailpit", "Smtp__Port=1025", "Smtp__UseSsl=false",
            settings.JwtSigningKey.Apply(k => $"Jwt__SigningKey={k}"),
            $"ConnectionStrings__SpeechBlobs=DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey={AzuriteAccountKey};BlobEndpoint=http://azurite:10000/devstoreaccount1;",
            "Speech__Endpoint=http://tts:5000/v1/audio/speech", settings.TtsApiKey.Apply(k => $"Speech__ApiKey={k}"),
            $"Speech__PublicBlobBaseUrl=http://127.0.0.1:{settings.AzuritePort}",
            $"AI__Provider={settings.ChatProvider}",
            $"AI__EmbeddingProvider={settings.EmbeddingProvider}",
            $"AI__Ollama__Endpoint={LocalDockerSettings.Read("AI__Ollama__Endpoint") ?? "http://ollama:11434/v1"}",
            $"Knowledge__Provider={LocalDockerSettings.Read("Knowledge__Provider") ?? "InMemory"}",
            $"Billing__Provider={LocalDockerSettings.Read("Billing__Provider") ?? "Disabled"}"
        };
        if (settings.SpeechAnalysis) env.Add("AI__SpeechAnalysis__Endpoint=http://speech-analysis:8000/analyze");
        string[] optional =
        [
            "Smtp__FromEmail", "Smtp__FromName", "Jwt__Issuer", "Jwt__Audience", "Jwt__AccessTokenMinutes",
            "Jwt__RefreshTokenDays", "Speech__Provider", "Speech__DefaultSpanishVoice", "Knowledge__CollectionName",
            "Translation__MonthlyCharacterLimit", "Translation__CacheSeconds",
            "Translation__InteractiveNmtBudgetSeconds", "Translation__InteractiveNmtAttemptTimeoutSeconds",
            "Translation__MaxNmtAttemptsPerProvider", "Translation__AiBudgetSeconds",
            "Translation__TicketWaitMaxSeconds", "Translation__AttemptRecoveryCutoffSeconds",
            "Translation__Azure__Region", "AI__SpeechAnalysis__TimeoutSeconds",
            "Billing__MonthlyTranslationCharacters__Free", "Billing__MonthlyTranslationCharacters__Pro",
            "Billing__MonthlyTranslationCharacters__Ultra", "Billing__MonthlyTranslationCharacters__Team",
            "AI__Timeout", "AI__Retry__MaxRetries", "AI__Retry__BaseDelayMs", "AI__Retry__MaxDelayMs", "AI__Retry__JitterFactor",
            "AI__Ollama__Model", "AI__Ollama__EmbeddingModel", "AI__Ollama__EmbeddingDimensions",
            "AI__OpenAI__Endpoint", "AI__OpenAI__Model", "AI__OpenAI__Region", "AI__OpenAI__EmbeddingModel", "AI__OpenAI__EmbeddingDimensions",
            "AI__AzureAI__Endpoint", "AI__AzureAI__Model", "AI__AzureAI__Region", "AI__AzureAI__EmbeddingModel", "AI__AzureAI__EmbeddingDimensions"
        ];
        foreach (var key in optional)
            if (LocalDockerSettings.Read(key) is { } value) env.Add($"{key}={value}");
        return env;
    }

    private static string Image(string key) => LocalDockerSettings.Required($"LANGLAB_IMAGE_{key}");

    private ContainerVolumeArgs Storage(string name, string path)
    {
        var volume = settings.ExistingVolumePrefix is { } prefix
            ? Volume.Get(name, $"{prefix}-{name}")
            : new Volume(name, new VolumeArgs { Name = $"{settings.Prefix}-{name}" }, new CustomResourceOptions { Protect = true });
        return new ContainerVolumeArgs { VolumeName = volume.Name, ContainerPath = path };
    }

    private static ContainerPortArgs Port(int container, int host) =>
        new() { Internal = container, External = host, Ip = "127.0.0.1" };

    private static ContainerHealthcheckArgs Health(params string[] command) =>
        new() { Tests = command, Interval = "5s", Timeout = "5s", Retries = 25, StartPeriod = "15s" };

    private Container Service(string name, ContainerArgs args, params Resource[] dependencies)
    {
        args.Restart = "unless-stopped";
        args.Wait = true;
        args.WaitTimeout = 180;
        return Register(name, args, dependencies);
    }

    private Output<string> Job(string name, ContainerArgs args, params Resource[] dependencies)
    {
        args.Attach = true;
        args.MustRun = false;
        var job = Register(name, args, dependencies);
        return job.ExitCode.Apply(code => code == 0 ? name : throw new InvalidOperationException($"{name} exited with code {code}."));
    }

    private Container Register(string name, ContainerArgs args, Resource[] dependencies)
    {
        args.Name = $"{settings.Prefix}-{name}";
        args.NetworksAdvanced.Add(new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { name } });
        return new Container(name, args, new CustomResourceOptions
        {
            DependsOn = dependencies,
            DeleteBeforeReplace = true,
            AdditionalSecretOutputs = { "envs", "uploads" }
        });
    }

    private const string ListenForPayments = """
        rm -f /tmp/ready
        export STRIPE_API_KEY="$(cat /run/secrets/api)"
        signing=$(stripe listen --device-name langlab-desktop --print-secret 2>/dev/null)
        if [ -z "$signing" ] || [ "$signing" != "$(cat /run/secrets/signing)" ]; then
          echo "Stripe signing secret mismatch. Run configure-local-secrets.ps1 -UseStripeCli."
          exit 1
        fi
        touch /tmp/ready
        exec stripe listen --device-name langlab-desktop \
          --events invoice.paid,invoice.payment_failed,checkout.session.completed,checkout.session.async_payment_succeeded,charge.refunded,customer.subscription.updated,customer.subscription.deleted \
          --forward-to http://app:8080/api/billing/webhooks/stripe >/dev/null 2>&1
        """;

    private const string PreloadVoices = """
        for voice in $TTS_VOICES; do
          curl -fsS http://tts:5000/v1/audio/speech -H "Authorization: Bearer $TTS_API_KEY" \
            -H "Content-Type: application/json" \
            -d "{\"model\":\"$voice\",\"voice\":\"$voice\",\"input\":\"Hola\",\"response_format\":\"mp3\"}" -o /dev/null
        done
        """;

    private const string PrepareModels = """
        prepare() {
          ollama show "$1" >/dev/null 2>&1 || ollama pull "$1"
          printf "FROM %s\nPARAMETER num_thread %s\n" "$1" "$NUM_THREAD" > /tmp/Modelfile
          ollama create "$2" -f /tmp/Modelfile
        }
        prepare "$CHAT_MODEL" langlab-chat
        prepare "$EMBED_MODEL" langlab-embed
        """;
}
