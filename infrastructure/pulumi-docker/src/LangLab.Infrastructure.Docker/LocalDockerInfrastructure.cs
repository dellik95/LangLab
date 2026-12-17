using Pulumi;
using Pulumi.Docker;
using Pulumi.Docker.Inputs;

namespace LangLab.Infrastructure.Docker;

public static class LocalDockerInfrastructure
{
    private const string AzuriteAccountKey =
        "Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==";

    public static IDictionary<string, object?> Deploy()
    {
        var cfg = new LocalDockerSettings(new Pulumi.Config());
        var repoRoot = ResolveRepositoryRoot();

        // 1. Dedicated bridge network & persistent volumes (SQL, Redis, Azurite, Piper TTS, Ollama AI+Embeddings)
        var network = new Network($"{cfg.Prefix}-net", new NetworkArgs
        {
            Name = $"{cfg.Prefix}-net",
            Driver = "bridge"
        });

        var sqlVolume = new Volume($"{cfg.Prefix}-sql-data", new VolumeArgs { Name = $"{cfg.Prefix}-sql-data" });
        var redisVolume = new Volume($"{cfg.Prefix}-redis-data", new VolumeArgs { Name = $"{cfg.Prefix}-redis-data" });
        var blobVolume = new Volume($"{cfg.Prefix}-speech-blobs", new VolumeArgs { Name = $"{cfg.Prefix}-speech-blobs" });
        var ttsVolume = new Volume($"{cfg.Prefix}-tts-models", new VolumeArgs { Name = $"{cfg.Prefix}-tts-models" });
        var ollamaVolume = new Volume($"{cfg.Prefix}-ollama-models", new VolumeArgs { Name = $"{cfg.Prefix}-ollama-models" });

        // 2. Pull backing service images
        var sqlImage = new RemoteImage("sqlserver-image", new RemoteImageArgs
        {
            Name = "mcr.microsoft.com/mssql/server:2022-latest",
            KeepLocally = true
        });

        var redisImage = new RemoteImage("redis-image", new RemoteImageArgs
        {
            Name = "redis:7-alpine",
            KeepLocally = true
        });

        var azuriteImage = new RemoteImage("azurite-image", new RemoteImageArgs
        {
            Name = "mcr.microsoft.com/azure-storage/azurite:3.35.0",
            KeepLocally = true
        });

        var mailpitImage = new RemoteImage("mailpit-image", new RemoteImageArgs
        {
            Name = "axllent/mailpit:latest",
            KeepLocally = true
        });

        // 3. Core backing containers
        var sqlContainer = new Container("sqlserver", new ContainerArgs
        {
            Name = $"{cfg.Prefix}-sqlserver",
            Image = sqlImage.ImageId,
            Restart = "unless-stopped",
            Envs =
            {
                "ACCEPT_EULA=Y",
                "MSSQL_PID=Developer",
                cfg.SqlSaPassword.Apply(pwd => $"MSSQL_SA_PASSWORD={pwd}")
            },
            Ports =
            {
                new ContainerPortArgs { Internal = 1433, External = cfg.SqlPort }
            },
            Volumes =
            {
                new ContainerVolumeArgs { VolumeName = sqlVolume.Name, ContainerPath = "/var/opt/mssql" }
            },
            NetworksAdvanced =
            {
                new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "sqlserver" } }
            },
            Healthcheck = new ContainerHealthcheckArgs
            {
                Tests =
                {
                    "CMD-SHELL",
                    "/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P \"$MSSQL_SA_PASSWORD\" -C -Q \"SELECT 1\" || /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P \"$MSSQL_SA_PASSWORD\" -Q \"SELECT 1\""
                },
                Interval = "5s",
                Timeout = "5s",
                Retries = 25,
                StartPeriod = "15s"
            }
        });

        var redisContainer = new Container("redis", new ContainerArgs
        {
            Name = $"{cfg.Prefix}-redis",
            Image = redisImage.ImageId,
            Restart = "unless-stopped",
            Command = { "redis-server", "--appendonly", "yes" },
            Ports =
            {
                new ContainerPortArgs { Internal = 6379, External = cfg.RedisPort }
            },
            Volumes =
            {
                new ContainerVolumeArgs { VolumeName = redisVolume.Name, ContainerPath = "/data" }
            },
            NetworksAdvanced =
            {
                new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "redis" } }
            },
            Healthcheck = new ContainerHealthcheckArgs
            {
                Tests = { "CMD", "redis-cli", "ping" },
                Interval = "5s",
                Timeout = "3s",
                Retries = 10
            }
        });

        var azuriteContainer = new Container("azurite", new ContainerArgs
        {
            Name = $"{cfg.Prefix}-azurite",
            Image = azuriteImage.ImageId,
            Restart = "unless-stopped",
            Command = { "azurite-blob", "--blobHost", "0.0.0.0", "--location", "/data" },
            Ports =
            {
                new ContainerPortArgs { Internal = 10000, External = cfg.AzuritePort, Ip = "127.0.0.1" }
            },
            Volumes =
            {
                new ContainerVolumeArgs { VolumeName = blobVolume.Name, ContainerPath = "/data" }
            },
            NetworksAdvanced =
            {
                new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "azurite" } }
            },
            Healthcheck = new ContainerHealthcheckArgs
            {
                Tests =
                {
                    "CMD",
                    "node",
                    "-e",
                    "const net=require('net');const s=net.connect(10000,'127.0.0.1',()=>{s.end();process.exit(0)});s.on('error',()=>process.exit(1));"
                },
                Interval = "5s",
                Timeout = "3s",
                Retries = 10
            }
        });

        var mailpitContainer = new Container("mailpit", new ContainerArgs
        {
            Name = $"{cfg.Prefix}-mailpit",
            Image = mailpitImage.ImageId,
            Restart = "unless-stopped",
            Ports =
            {
                new ContainerPortArgs { Internal = 1025, External = cfg.MailpitSmtpPort },
                new ContainerPortArgs { Internal = 8025, External = cfg.MailpitUiPort }
            },
            NetworksAdvanced =
            {
                new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "mailpit" } }
            },
            Healthcheck = new ContainerHealthcheckArgs
            {
                Tests = { "CMD", "wget", "-qO-", "http://localhost:8025/livez" },
                Interval = "5s",
                Timeout = "3s",
                Retries = 10
            }
        });

        // 4. Local Piper Neural TTS + Voice Model Pre-loader
        Container? ttsInitContainer = null;
        if (cfg.EnableTts)
        {
            var ttsImage = new RemoteImage("tts-image", new RemoteImageArgs
            {
                Name = "kamilkrawiec/piper-openai-tts:latest",
                KeepLocally = true
            });

            var curlImage = new RemoteImage("curl-image", new RemoteImageArgs
            {
                Name = "curlimages/curl:8.12.1",
                KeepLocally = true
            });

            var ttsContainer = new Container("tts", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-tts",
                Image = ttsImage.ImageId,
                Restart = "unless-stopped",
                Envs =
                {
                    cfg.TtsApiKey.Apply(k => $"API_KEY={k}")
                },
                Ports =
                {
                    new ContainerPortArgs { Internal = 5000, External = cfg.TtsPort }
                },
                Volumes =
                {
                    new ContainerVolumeArgs { VolumeName = ttsVolume.Name, ContainerPath = "/data" }
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "tts" } }
                },
                Healthcheck = new ContainerHealthcheckArgs
                {
                    Tests = { "CMD-SHELL", "python -c \"import urllib.request; urllib.request.urlopen('http://localhost:5000/healthz')\"" },
                    Interval = "10s",
                    Timeout = "5s",
                    Retries = 10
                }
            });

            ttsInitContainer = new Container("tts-init", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-tts-init",
                Image = curlImage.ImageId,
                MustRun = false,
                Attach = true,
                Logs = true,
                Wait = false,
                Entrypoints = { "/bin/sh", "-c" },
                Command =
                {
                    "for i in $(seq 1 20); do curl -fsS http://tts:5000/healthz && break; sleep 2; done; " +
                    "for voice in $TTS_VOICES; do " +
                    "echo \"Pre-warming Piper TTS voice: $voice...\"; " +
                    "curl -fsS -X POST http://tts:5000/v1/audio/speech " +
                    "-H \"Authorization: Bearer $TTS_API_KEY\" " +
                    "-H \"Content-Type: application/json\" " +
                    "-d \"{\\\"model\\\":\\\"$voice\\\",\\\"voice\\\":\\\"$voice\\\",\\\"input\\\":\\\"Hola\\\",\\\"response_format\\\":\\\"mp3\\\"}\" -o /dev/null || exit 1; " +
                    "done"
                },
                Envs =
                {
                    cfg.TtsApiKey.Apply(k => $"TTS_API_KEY={k}"),
                    $"TTS_VOICES={cfg.TtsPreloadVoices}"
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name }
                }
            }, new CustomResourceOptions { DependsOn = { ttsContainer } });
        }

        // 5. Local Ollama AI Chat LLM + Embedding Model Server & Model Puller
        Container? ollamaInitContainer = null;
        if (cfg.EnableOllama)
        {
            var ollamaImage = new RemoteImage("ollama-image", new RemoteImageArgs
            {
                Name = "ollama/ollama:latest",
                KeepLocally = true
            });

            var ollamaContainer = new Container("ollama", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-ollama",
                Image = ollamaImage.ImageId,
                Restart = "unless-stopped",
                Envs = { "OLLAMA_KEEP_ALIVE=30m" },
                Ports =
                {
                    new ContainerPortArgs { Internal = 11434, External = cfg.OllamaPort }
                },
                Volumes =
                {
                    new ContainerVolumeArgs { VolumeName = ollamaVolume.Name, ContainerPath = "/root/.ollama" }
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "ollama" } }
                },
                Healthcheck = new ContainerHealthcheckArgs
                {
                    Tests = { "CMD", "ollama", "list" },
                    Interval = "5s",
                    Timeout = "5s",
                    Retries = 20,
                    StartPeriod = "5s"
                }
            });

            ollamaInitContainer = new Container("ollama-init", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-ollama-init",
                Image = ollamaImage.ImageId,
                MustRun = false,
                Attach = true,
                Logs = true,
                Wait = false,
                Entrypoints = { "/bin/sh", "-c" },
                Command =
                {
                    "for i in $(seq 1 20); do ollama list >/dev/null 2>&1 && break; sleep 2; done; " +
                    "ollama pull \"$CHAT_MODEL\" && " +
                    "printf \"FROM %s\\nPARAMETER num_thread %s\\n\" \"$CHAT_MODEL\" \"$NUM_THREAD\" > /tmp/Modelfile.chat && " +
                    "ollama create langlab-chat -f /tmp/Modelfile.chat && " +
                    "ollama pull \"$EMBED_MODEL\" && " +
                    "printf \"FROM %s\\nPARAMETER num_thread %s\\n\" \"$EMBED_MODEL\" \"$NUM_THREAD\" > /tmp/Modelfile.embed && " +
                    "ollama create langlab-embed -f /tmp/Modelfile.embed && ollama list"
                },
                Envs =
                {
                    "OLLAMA_HOST=http://ollama:11434",
                    $"CHAT_MODEL={cfg.OllamaChatModel}",
                    $"EMBED_MODEL={cfg.OllamaEmbeddingModel}",
                    "NUM_THREAD=6"
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name }
                }
            }, new CustomResourceOptions { DependsOn = { ollamaContainer } });
        }

        // 6. Optional full containerized app stack (migrator -> content-importer -> LangLab API+SPA)
        var internalSqlConn = cfg.SqlSaPassword.Apply(pwd =>
            $"Server=sqlserver,1433;Database=LangLab;User Id=sa;Password={pwd};TrustServerCertificate=True;Encrypt=False;");
        var hostSqlConn = cfg.SqlSaPassword.Apply(pwd =>
            $"Server=localhost,{cfg.SqlPort};Database=LangLab;User Id=sa;Password={pwd};TrustServerCertificate=True;Encrypt=False;");

        if (cfg.EnableFullApp)
        {
            var toolsDockerfile = Path.Combine(repoRoot, "infrastructure", "local", "Dockerfile.tools");
            var appDockerfile = Path.Combine(repoRoot, "src", "backend", "LangLab.Api", "Dockerfile");

            var migratorImage = new Image("migrator-image", new ImageArgs
            {
                ImageName = $"{cfg.Prefix}-migrator:local",
                SkipPush = true,
                Build = new DockerBuildArgs
                {
                    Context = repoRoot,
                    Dockerfile = toolsDockerfile,
                    Target = "migrator"
                }
            });

            var importerImage = new Image("importer-image", new ImageArgs
            {
                ImageName = $"{cfg.Prefix}-importer:local",
                SkipPush = true,
                Build = new DockerBuildArgs
                {
                    Context = repoRoot,
                    Dockerfile = toolsDockerfile,
                    Target = "importer"
                }
            });

            var appImage = new Image("app-image", new ImageArgs
            {
                ImageName = $"{cfg.Prefix}-app:local",
                SkipPush = true,
                Build = new DockerBuildArgs
                {
                    Context = repoRoot,
                    Dockerfile = appDockerfile
                }
            });

            var migratorContainer = new Container("migrator", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-migrator",
                Image = migratorImage.ImageName,
                MustRun = false,
                Attach = true,
                Logs = true,
                Wait = false,
                Entrypoints = { "/bin/bash", "-c" },
                Command =
                {
                    "for i in $(seq 1 30); do dotnet /app/LangLab.Migrator.dll && exit 0; echo \"Waiting for SQL Server ($i/30)...\"; sleep 3; done; exit 1"
                },
                Envs =
                {
                    internalSqlConn.Apply(c => $"ConnectionStrings__DefaultConnection={c}"),
                    $"BootstrapAdmin__Email={cfg.BootstrapAdminEmail}",
                    cfg.BootstrapAdminPassword.Apply(p => $"BootstrapAdmin__Password={p}"),
                    $"BootstrapAdmin__DisplayName={cfg.BootstrapAdminDisplayName}"
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name }
                }
            }, new CustomResourceOptions { DependsOn = { sqlContainer } });

            const string redisConnection = "ConnectionStrings__Redis=redis:6379";
            var importerContainer = new Container("content-importer", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-content-importer",
                Image = importerImage.ImageName,
                MustRun = false,
                Attach = true,
                Logs = true,
                Wait = false,
                Envs =
                {
                    internalSqlConn.Apply(c => $"ConnectionStrings__DefaultConnection={c}"),
                    redisConnection
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name }
                }
            }, new CustomResourceOptions { DependsOn = { migratorContainer, redisContainer } });

            var appDeps = new InputList<Resource>
            {
                sqlContainer,
                redisContainer,
                azuriteContainer,
                mailpitContainer,
                importerContainer
            };
            if (ttsInitContainer is not null)
            {
                appDeps.Add(ttsInitContainer);
            }
            if (ollamaInitContainer is not null)
            {
                appDeps.Add(ollamaInitContainer);
            }

            var appEnvs = new InputList<string>
            {
                "ASPNETCORE_ENVIRONMENT=Development",
                "ASPNETCORE_URLS=http://+:8080",
                internalSqlConn.Apply(c => $"ConnectionStrings__DefaultConnection={c}"),
                redisConnection,
                $"ConnectionStrings__SpeechBlobs=DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey={AzuriteAccountKey};BlobEndpoint=http://azurite:10000/devstoreaccount1;",
                "Smtp__Host=mailpit",
                "Smtp__Port=1025",
                "Smtp__FromEmail=no-reply@langlab.local",
                "Smtp__FromName=LangLab Local",
                "Smtp__UseSsl=false",
                "Jwt__Issuer=https://api.langlab.local",
                "Jwt__Audience=langlab-web",
                cfg.JwtSigningKey.Apply(k => $"Jwt__SigningKey={k}"),
                "Jwt__AccessTokenMinutes=15",
                "Jwt__RefreshTokenDays=14",
                $"PublicApp__BaseUrl=http://localhost:{cfg.AppPort}",
                "Speech__Provider=OpenAiCompatible",
                "Speech__Endpoint=http://tts:5000/v1/audio/speech",
                cfg.TtsApiKey.Apply(k => $"Speech__ApiKey={k}"),
                "Speech__DefaultSpanishVoice=es_ES-davefx-medium",
                $"Speech__PublicBlobBaseUrl=http://127.0.0.1:{cfg.AzuritePort}",
                $"Billing__Provider={cfg.BillingProvider}",
                $"Billing__Stripe__PublishableKey={cfg.StripePublishableKey}"
            };

            if (cfg.EnableOllama)
            {
                appEnvs.Add("Ai__Provider=OpenAiCompatible");
                appEnvs.Add("Ai__MinTimeoutSeconds=120");
                appEnvs.Add("Ai__OpenAiCompatible__Endpoint=http://ollama:11434/v1");
                appEnvs.Add("Ai__OpenAiCompatible__Model=langlab-chat");
                appEnvs.Add("Ai__OpenAiCompatible__ApiKey=ollama");
                appEnvs.Add("Ai__Embeddings__Provider=OpenAiCompatible");
                appEnvs.Add("Ai__Embeddings__Endpoint=http://ollama:11434/v1");
                appEnvs.Add("Ai__Embeddings__Model=langlab-embed");
                appEnvs.Add("Ai__Embeddings__ApiKey=ollama");
                appEnvs.Add("Ai__Embeddings__Dimensions=768");
                appEnvs.Add("Knowledge__Provider=InMemory");
                appEnvs.Add("Knowledge__CollectionName=knowledge");
            }

            // External service secrets (Google OIDC, Google Translation, Stripe) mounted as read-only /run/secrets files via Docker uploads
            var secretUploads = new InputList<ContainerUploadArgs>();
            void MountSecretFile(string secretFileName, Output<string>? secretValue)
            {
                if (secretValue is null) return;
                secretUploads.Add(new ContainerUploadArgs
                {
                    File = $"/run/secrets/{secretFileName}",
                    Content = secretValue,
                    Permissions = "0400"
                });
            }

            MountSecretFile("Oidc__Google__ClientId", cfg.GoogleOidcClientId);
            MountSecretFile("Oidc__Google__ClientSecret", cfg.GoogleOidcClientSecret);
            if (!string.IsNullOrWhiteSpace(cfg.GoogleTranslationProject))
            {
                MountSecretFile("Translation__Google__Project", Output.Create(cfg.GoogleTranslationProject));
            }
            MountSecretFile("Translation__Google__ServiceAccountJson", cfg.GoogleTranslationServiceAccountJson);
            MountSecretFile("Billing__Stripe__SecretKey", cfg.StripeSecretKey);
            MountSecretFile("Billing__Stripe__WebhookSecret", cfg.StripeWebhookSecret);

            _ = new Container("app", new ContainerArgs
            {
                Name = $"{cfg.Prefix}-app",
                Image = appImage.ImageName,
                Restart = "unless-stopped",
                Envs = appEnvs,
                Uploads = secretUploads,
                Ports =
                {
                    new ContainerPortArgs { Internal = 8080, External = cfg.AppPort }
                },
                NetworksAdvanced =
                {
                    new ContainerNetworksAdvancedArgs { Name = network.Name, Aliases = { "app" } }
                },
                Healthcheck = new ContainerHealthcheckArgs
                {
                    Tests =
                    {
                        "CMD-SHELL",
                        "bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080 && printf \"GET /health/live HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\n\\r\\n\" >&3 && grep -q \"200 OK\" <&3'"
                    },
                    Interval = "10s",
                    Timeout = "5s",
                    Retries = 12,
                    StartPeriod = "15s"
                }
            }, new CustomResourceOptions { DependsOn = appDeps });
        }

        return new Dictionary<string, object?>
        {
            ["networkName"] = network.Name,
            ["appUrl"] = cfg.EnableFullApp ? $"http://localhost:{cfg.AppPort}" : "disabled (enableFullApp=false)",
            ["healthLiveUrl"] = cfg.EnableFullApp ? $"http://localhost:{cfg.AppPort}/health/live" : "disabled",
            ["mailpitUiUrl"] = $"http://localhost:{cfg.MailpitUiPort}",
            ["azuriteBlobEndpoint"] = $"http://127.0.0.1:{cfg.AzuritePort}/devstoreaccount1",
            ["ttsEndpoint"] = cfg.EnableTts ? $"http://localhost:{cfg.TtsPort}/v1/audio/speech" : "disabled",
            ["ttsPreloadVoices"] = cfg.EnableTts ? cfg.TtsPreloadVoices : "disabled",
            ["ollamaEndpoint"] = cfg.EnableOllama ? $"http://localhost:{cfg.OllamaPort}/v1" : "disabled",
            ["ollamaChatModel"] = cfg.EnableOllama ? cfg.OllamaChatModel : "disabled",
            ["ollamaEmbeddingModel"] = cfg.EnableOllama ? cfg.OllamaEmbeddingModel : "disabled",
            ["redisConnectionString"] = $"localhost:{cfg.RedisPort}",
            ["sqlConnectionString"] = Output.CreateSecret(hostSqlConn)
        };
    }

    private static string ResolveRepositoryRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "docker-compose.yml")) &&
                Directory.Exists(Path.Combine(dir.FullName, "src", "backend")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate LangLab repository root (expected docker-compose.yml and src/backend).");
    }
}
