using Pulumi;
using LangLab.Infrastructure.Shared;
using LangLab.Infrastructure.BuildingBlocks;
using Sql = Pulumi.AzureNative.Sql;
using Storage = Pulumi.AzureNative.Storage;
using Authorization = Pulumi.AzureNative.Authorization;
using Redis = Pulumi.AzureNative.Redis;
using Resources = Pulumi.AzureNative.Resources;
using CosmosDB = Pulumi.AzureNative.CosmosDB;
using CognitiveServices = Pulumi.AzureNative.CognitiveServices;
using ManagedIdentity = Pulumi.AzureNative.ManagedIdentity;
using KeyVault = Pulumi.AzureNative.KeyVault;
using App = Pulumi.AzureNative.App;
using ApplicationInsights = Pulumi.AzureNative.ApplicationInsights;
using OperationalInsights = Pulumi.AzureNative.OperationalInsights;
using ContainerRegistry = Pulumi.AzureNative.ContainerRegistry;

namespace LangLab.Infrastructure.Core;

public static class AzureInfrastructure
{
    public static IDictionary<string, object?> Deploy()
    {
        var config = new Config("langlab");
        var settings = new InfrastructureSettings(config);
        var environment = settings.Environment;
        var location = settings.Location;
        var sqlLocation = settings.SqlLocation;
        var containerRegistryServer = settings.ContainerRegistryServer;
        var apiImageTag = settings.ApiImageTag;
        var enableRedis = settings.EnableRedis;
        var enableAcr = settings.EnableAcr;
        var enableMonitoring = settings.EnableMonitoring;
        var requireEmailVerification = settings.RequireEmailVerification;
        var sqlUseFreeOffer = settings.SqlUseFreeOffer;
        var sqlSkuName = settings.SqlSkuName;
        var sqlAutoPauseDelayMinutes = settings.SqlAutoPauseDelayMinutes;
        var sqlBackupRetentionDays = settings.SqlBackupRetentionDays;
        var blobRetentionDays = settings.BlobRetentionDays;
        var enableDeletionLocks = settings.EnableDeletionLocks;
        var redisCapacity = settings.RedisCapacity;
        var minReplicas = settings.MinReplicas;
        var maxReplicas = settings.MaxReplicas;
        var apiCpu = settings.ApiCpu;
        var apiMemory = settings.ApiMemory;
        var logDailyQuotaGb = settings.LogDailyQuotaGb;
        var alertEmail = settings.AlertEmail;
        var sloErrorRateThresholdPercent = settings.SloErrorRateThresholdPercent;
        var sloP95LatencyMs = settings.SloP95LatencyMs;
        var sqlAdminLogin = settings.SqlAdminLogin;
        var sqlServerCustomName = settings.SqlServerCustomName;
        var sqlAdminPassword = settings.SqlAdminPassword;
        var jwtSigningKey = settings.JwtSigningKey;
        var azureOpenAiEndpoint = settings.AzureOpenAiEndpoint;
        var azureOpenAiDeployment = settings.AzureOpenAiDeployment;
        var azureOpenAiRegion = settings.AzureOpenAiRegion;
        var azureOpenAiResourceId = settings.AzureOpenAiResourceId;
        var azureOpenAiApiKey = settings.AzureOpenAiApiKey;
        var publicAppBaseUrl = settings.PublicAppBaseUrl;
        var namePrefix = settings.NamePrefix;
        var compactPrefix = settings.CompactPrefix;
        var commonTags = new InputMap<string> { { "project", "LangLab" }, { "environment", environment }, { "managedBy", "pulumi" }, { "dataResidency", "EU" }, { "finOpsTier", "free-first" },
};
        var clientConfig = Authorization.GetClientConfig.Invoke();
        var resourceGroup = new Resources.ResourceGroup("rg", new Resources.ResourceGroupArgs
        {
            ResourceGroupName = $"rg-{namePrefix}",
            Location = location,
            Tags = commonTags,
        });
        var appIdentity = new ManagedIdentity.UserAssignedIdentity("app-identity", new ManagedIdentity.UserAssignedIdentityArgs
        {
            ResourceGroupName = resourceGroup.Name,
            ResourceName = $"id-{namePrefix}-app",
            Location = location,
            Tags = commonTags,
        });
        var logAnalytics = enableMonitoring ? new OperationalInsights.Workspace("logs", new OperationalInsights.WorkspaceArgs
        {
            ResourceGroupName = resourceGroup.Name,
            WorkspaceName = $"log-{namePrefix}",
            Location = location,
            Sku = new OperationalInsights.Inputs.WorkspaceSkuArgs
            {
                Name = "PerGB2018",
            },
            RetentionInDays = 30,
            WorkspaceCapping = new OperationalInsights.Inputs.WorkspaceCappingArgs
            {
                DailyQuotaGb = logDailyQuotaGb,
            },
            Tags = commonTags,
        }) : null;
        var appInsights = logAnalytics is not null ? new ApplicationInsights.Component("insights", new ApplicationInsights.ComponentArgs
        {
            ResourceGroupName = resourceGroup.Name,
            ResourceName = $"appi-{namePrefix}",
            Location = location,
            ApplicationType = "web",
            Kind = "web",
            WorkspaceResourceId = logAnalytics.Id,
            SamplingPercentage = 50,
            RetentionInDays = 30,
            Tags = commonTags,
        }) : null;
        var keyVault = new KeyVault.Vault("kv", new KeyVault.VaultArgs
        {
            ResourceGroupName = resourceGroup.Name,
            VaultName = $"kv-{compactPrefix}",
            Location = location,
            Properties = new KeyVault.Inputs.VaultPropertiesArgs
            {
                TenantId = clientConfig.Apply(c => c.TenantId),
                EnableRbacAuthorization = true,
                EnableSoftDelete = true,
                SoftDeleteRetentionInDays = 90,
                EnablePurgeProtection = environment == "prod" ? true : null,
                Sku = new KeyVault.Inputs.SkuArgs
                {
                    Family = "A",
                    Name = KeyVault.SkuName.Standard,
                },
            },
            Tags = commonTags,
        });
        var registry = enableAcr ? new ContainerRegistry.Registry("acr", new ContainerRegistry.RegistryArgs
        {
            ResourceGroupName = resourceGroup.Name,
            RegistryName = $"acr{compactPrefix}",
            Location = location,
            Sku = new ContainerRegistry.Inputs.SkuArgs
            {
                Name = "Basic",
            },
            AdminUserEnabled = false,
            Tags = commonTags,
        }) : null;
        Input<string> effectiveRegistryServer = registry is null ? containerRegistryServer : registry.LoginServer;
        var sqlServer = new Sql.Server("sql", new Sql.ServerArgs
        {
            ResourceGroupName = resourceGroup.Name,
            ServerName = sqlServerCustomName ?? $"sql-{namePrefix}",
            Location = sqlLocation,
            AdministratorLogin = sqlAdminLogin,
            AdministratorLoginPassword = sqlAdminPassword,
            MinimalTlsVersion = "1.2",
            PublicNetworkAccess = "Enabled",
            Tags = commonTags,
        });
        new Sql.FirewallRule("sql-allow-azure", new Sql.FirewallRuleArgs
        {
            ResourceGroupName = resourceGroup.Name,
            ServerName = sqlServer.Name,
            FirewallRuleName = "AllowAllWindowsAzureIps",
            StartIpAddress = "0.0.0.0",
            EndIpAddress = "0.0.0.0",
        });
        var sqlDatabase = new Sql.Database("sqldb", new Sql.DatabaseArgs
        {
            ResourceGroupName = resourceGroup.Name,
            ServerName = sqlServer.Name,
            DatabaseName = "LangLab",
            Location = sqlLocation,
            Sku = sqlUseFreeOffer ? new Sql.Inputs.SkuArgs
            {
                Name = "GP_S_Gen5",
                Tier = "GeneralPurpose",
                Family = "Gen5",
                Capacity = 1,
            } : new Sql.Inputs.SkuArgs
            {
                Name = sqlSkuName,
            },
            AutoPauseDelay = sqlUseFreeOffer ? sqlAutoPauseDelayMinutes : null,
            MinCapacity = sqlUseFreeOffer ? 0.5 : null,
            UseFreeLimit = sqlUseFreeOffer ? true : null,
            FreeLimitExhaustionBehavior = sqlUseFreeOffer ? (InputUnion<string, Sql.FreeLimitExhaustionBehavior>)"AutoPause" : null,
            ZoneRedundant = false,
            Tags = commonTags,
        });
        var redis = enableRedis ? new Redis.Redis("redis", new Redis.RedisArgs
        {
            ResourceGroupName = resourceGroup.Name,
            Name = $"redis-{namePrefix}",
            Location = location,
            MinimumTlsVersion = "1.2",
            EnableNonSslPort = false,
            Sku = new Redis.Inputs.SkuArgs
            {
                Name = "Basic",
                Family = "C",
                Capacity = redisCapacity,
            },
            Tags = commonTags,
        }) : null;
        var storageAccount = new Storage.StorageAccount("storage", new Storage.StorageAccountArgs
        {
            ResourceGroupName = resourceGroup.Name,
            AccountName = $"st{compactPrefix}",
            Location = location,
            Sku = new Storage.Inputs.SkuArgs
            {
                Name = "Standard_LRS",
            },
            Kind = Storage.Kind.StorageV2,
            AccessTier = Storage.AccessTier.Hot,
            MinimumTlsVersion = "TLS1_2",
            AllowBlobPublicAccess = false,
            EnableHttpsTrafficOnly = true,
            Tags = commonTags,
        });
        new Storage.BlobContainer("tts-audio", new Storage.BlobContainerArgs
        {
            ResourceGroupName = resourceGroup.Name,
            AccountName = storageAccount.Name,
            ContainerName = "tts",
            PublicAccess = Storage.PublicAccess.None,
        });
        var dataProtection = new LangLabDataProtection("data-protection", new DataProtectionArgs
        {
            Environment = environment,
            ResourceGroupName = resourceGroup.Name,
            SqlServerName = sqlServer.Name,
            SqlDatabaseName = sqlDatabase.Name,
            SqlServerId = sqlServer.Id,
            SqlBackupRetentionDays = sqlBackupRetentionDays,
            StorageAccountName = storageAccount.Name,
            StorageAccountId = storageAccount.Id,
            BlobRetentionDays = blobRetentionDays,
            KeyVaultId = keyVault.Id,
            ApiPrincipalId = appIdentity.PrincipalId,
            AcrId = registry is null ? (Input<string>?)null : registry.Id,
            AzureOpenAiResourceId = azureOpenAiResourceId is null ? null : (Input<string>)azureOpenAiResourceId,
            EnableDeletionLocks = enableDeletionLocks,
        });
        var sqlConnectionString = Output.Format($"Server=tcp:{sqlServer.FullyQualifiedDomainName},1433;Initial Catalog={sqlDatabase.Name};User ID={sqlAdminLogin};Password={sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;");
        var sqlConnectionSecret = new KeyVault.Secret("kv-secret-sql-connection", new KeyVault.SecretArgs
        {
            ResourceGroupName = resourceGroup.Name,
            VaultName = keyVault.Name,
            SecretName = "sql-connection",
            Properties = new KeyVault.Inputs.SecretPropertiesArgs
            {
                Value = sqlConnectionString,
            },
        });
        var jwtSigningKeySecret = new KeyVault.Secret("kv-secret-jwt-signing-key", new KeyVault.SecretArgs
        {
            ResourceGroupName = resourceGroup.Name,
            VaultName = keyVault.Name,
            SecretName = "jwt-signing-key",
            Properties = new KeyVault.Inputs.SecretPropertiesArgs
            {
                Value = jwtSigningKey,
            },
        });
        var sharedKeys = logAnalytics is not null ? OperationalInsights.GetSharedKeys.Invoke(new OperationalInsights.GetSharedKeysInvokeArgs
        {
            ResourceGroupName = resourceGroup.Name,
            WorkspaceName = logAnalytics.Name,
        }) : null;
        var containerEnv = new App.ManagedEnvironment("cae", new App.ManagedEnvironmentArgs
        {
            ResourceGroupName = resourceGroup.Name,
            EnvironmentName = $"cae-{namePrefix}",
            Location = location,
            AppLogsConfiguration = logAnalytics is not null && sharedKeys is not null ? new App.Inputs.AppLogsConfigurationArgs
            {
                Destination = "log-analytics",
                LogAnalyticsConfiguration = new App.Inputs.LogAnalyticsConfigurationArgs
                {
                    CustomerId = logAnalytics.CustomerId,
                    SharedKey = sharedKeys.Apply(k => k.PrimarySharedKey!),
                },
            } : new App.Inputs.AppLogsConfigurationArgs
            {

            },
            Tags = commonTags,
        });
        var apiSecrets = new List<App.Inputs.SecretArgs> {new App.Inputs.SecretArgs
{
Name = "sql-connection",
KeyVaultUrl = sqlConnectionSecret.Properties.Apply(p => p.SecretUriWithVersion!),
Identity = appIdentity.Id,
},
new App.Inputs.SecretArgs
{
Name = "jwt-signing-key",
KeyVaultUrl = jwtSigningKeySecret.Properties.Apply(p => p.SecretUriWithVersion!),
Identity = appIdentity.Id,
}};
        var aspNetCoreEnvironment = environment == "prod" ? "Production" : environment == "staging" ? "Staging" : "Development";
        Input<string> effectivePublicAppBaseUrl = publicAppBaseUrl is null ? Output.Format($"https://ca-{namePrefix}-api.{containerEnv.DefaultDomain}") : publicAppBaseUrl;
        var apiEnv = new List<App.Inputs.EnvironmentVarArgs>
{
new App.Inputs.EnvironmentVarArgs
{
Name = "ASPNETCORE_ENVIRONMENT",
Value = aspNetCoreEnvironment,
},
new App.Inputs.EnvironmentVarArgs
{
Name = "AZURE_CLIENT_ID",
Value = appIdentity.ClientId,
},
new App.Inputs.EnvironmentVarArgs
{
Name = "OTEL_SERVICE_NAME",
Value = $"langlab-api-{environment}",
},
new App.Inputs.EnvironmentVarArgs
{
Name = "ConnectionStrings__DefaultConnection",
SecretRef = "sql-connection",
},
new App.Inputs.EnvironmentVarArgs
{
Name = "Jwt__SigningKey",
SecretRef = "jwt-signing-key",
},
new App.Inputs.EnvironmentVarArgs
{
Name = "PublicApp__BaseUrl",
Value = effectivePublicAppBaseUrl,
},
new App.Inputs.EnvironmentVarArgs
{
Name = "Registration__RequireEmailVerification",
Value = requireEmailVerification.ToString().ToLowerInvariant(),
},
new App.Inputs.EnvironmentVarArgs
{
Name = "KeyVault__Uri",
Value = keyVault.Properties.Apply(p => p.VaultUri!),
},
new App.Inputs.EnvironmentVarArgs
{
Name = "Storage__AccountName",
Value = storageAccount.Name,
},
new App.Inputs.EnvironmentVarArgs
{
Name = "DataRetention__AiTranslationHistoryDays",
Value = "180",
},
new App.Inputs.EnvironmentVarArgs
{
Name = "DataRetention__PronunciationAudioDays",
Value = "30",
},
new App.Inputs.EnvironmentVarArgs
{
Name = "DataRetention__DataExportArchiveDays",
Value = "7",
},
new App.Inputs.EnvironmentVarArgs
{
Name = "DataRetention__SecurityAuditLogDays",
Value = "365",
},
};
        if (appInsights is not null) apiEnv.Insert(7, new() { Name = "APPLICATIONINSIGHTS_CONNECTION_STRING", Value = appInsights.ConnectionString });
        var knowledgeResources = new List<Resource>();
        if (config.GetBoolean("enableKnowledgeVectors") == true)
        {
            if (string.IsNullOrWhiteSpace(azureOpenAiEndpoint) || !Uri.TryCreate(azureOpenAiEndpoint, UriKind.Absolute, out var endpoint)
                || endpoint.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("An HTTPS azureOpenAiEndpoint is required for Knowledge vectors.");
            const int defaultEmbeddingDimensions = 1536;
            var dimensions = config.GetInt32("knowledgeEmbeddingDimensions") ?? defaultEmbeddingDimensions;
            var existingEmbedding = config.Get("knowledgeEmbeddingDeployment");
            if (dimensions <= 0 || (string.IsNullOrWhiteSpace(existingEmbedding) && dimensions != defaultEmbeddingDimensions))
                throw new InvalidOperationException("Use 1536 dimensions for the managed model or supply an existing deployment and its positive dimension count.");
            var serverless = config.GetBoolean("knowledgeServerless") ?? false;
            var capabilities = new List<CosmosDB.Inputs.CapabilityArgs>
            {
                new() { Name = "EnableNoSQLVectorSearch" },
            };
            if (serverless)
            {
                capabilities.Add(new() { Name = "EnableServerless" });
            }

            var account = new CosmosDB.DatabaseAccount("knowledge-account", new CosmosDB.DatabaseAccountArgs
            {
                AccountName = config.Get("knowledgeAccountName") is string accountName ? accountName : Output.Format($"llknowledge{environment}{clientConfig.Apply(c => c.SubscriptionId[..8])}"),
                ResourceGroupName = resourceGroup.Name,
                Location = location,
                Locations = [
                    new CosmosDB.Inputs.LocationArgs
                    {
                    LocationName = location,
                    FailoverPriority = 0,
                    },
                ],
                DatabaseAccountOfferType = CosmosDB.DatabaseAccountOfferType.Standard,
                Kind = "GlobalDocumentDB",
                Capabilities = capabilities,
                EnableFreeTier = !serverless,
                DisableLocalAuth = true,
                Tags = commonTags,
            });
            var database = new CosmosDB.SqlResourceSqlDatabase("knowledge-db", new CosmosDB.SqlResourceSqlDatabaseArgs
            {
                ResourceGroupName = resourceGroup.Name,
                AccountName = account.Name,
                DatabaseName = "langlab",
                Resource = new CosmosDB.Inputs.SqlDatabaseResourceArgs
                {
                    Id = "langlab",
                },
            });
            var container = new CosmosDB.SqlResourceSqlContainer("knowledge-chunks", new CosmosDB.SqlResourceSqlContainerArgs
            {
                ResourceGroupName = resourceGroup.Name,
                AccountName = account.Name,
                DatabaseName = database.Name,
                ContainerName = "knowledge",
                Options = serverless ? (Input<CosmosDB.Inputs.CreateUpdateOptionsArgs>?)null : new CosmosDB.Inputs.CreateUpdateOptionsArgs
                {
                    Throughput = 400,
                },
                Resource = new CosmosDB.Inputs.SqlContainerResourceArgs
                {
                    Id = "knowledge",
                    PartitionKey = new CosmosDB.Inputs.ContainerPartitionKeyArgs
                    {
                        Paths = ["/id"],
                        Kind = "Hash",
                        Version = 2,
                    },
                    VectorEmbeddingPolicy = new CosmosDB.Inputs.VectorEmbeddingPolicyArgs
                    {
                        VectorEmbeddings = [
                            new CosmosDB.Inputs.VectorEmbeddingArgs
                            {
                            Path = "/embedding",
                            DataType = "float32",
                            DistanceFunction = "cosine",
                            Dimensions = dimensions,
                            },
                        ],
                    },
                    IndexingPolicy = new CosmosDB.Inputs.IndexingPolicyArgs
                    {
                        Automatic = true,
                        IndexingMode = "consistent",
                        IncludedPaths = [
                            new CosmosDB.Inputs.IncludedPathArgs
                            {
                            Path = "/*",
                            },
                        ],
                        ExcludedPaths = [
                            new CosmosDB.Inputs.ExcludedPathArgs
                            {
                            Path = "/embedding/*",
                            },
                        ],
                        VectorIndexes = [
                            new CosmosDB.Inputs.VectorIndexArgs
                            {
                            Path = "/embedding",
                            Type = "quantizedFlat",
                            },
                        ],
                    },
                },
            });
            var access = new CosmosDB.SqlResourceSqlRoleAssignment("knowledge-access", new CosmosDB.SqlResourceSqlRoleAssignmentArgs
            {
                ResourceGroupName = resourceGroup.Name,
                AccountName = account.Name,
                PrincipalId = appIdentity.PrincipalId,
                RoleDefinitionId = Output.Format($"{account.Id}/sqlRoleDefinitions/00000000-0000-0000-0000-000000000002"),
                Scope = Output.Format($"{account.Id}/dbs/langlab/colls/knowledge"),
            }, new CustomResourceOptions
            {
                DependsOn = [container],
            });
            Input<string>? embeddingName = !string.IsNullOrWhiteSpace(existingEmbedding) ? (Input<string>)existingEmbedding : (Input<string>?)null;
            if (embeddingName is null)
            {
                var parts = System.Text.RegularExpressions.Regex.Match(azureOpenAiResourceId ?? "", @"/resourceGroups/([^/]+)/providers/Microsoft\.CognitiveServices/accounts/([^/]+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (!parts.Success || string.IsNullOrEmpty(azureOpenAiEndpoint))
                {
                    throw new InvalidOperationException("Knowledge vectors require the Azure OpenAI account and endpoint.");
                }
                var embedding = new CognitiveServices.Deployment("knowledge-embedding", new CognitiveServices.DeploymentArgs
                {
                    ResourceGroupName = parts.Groups[1].Value,
                    AccountName = parts.Groups[2].Value,
                    DeploymentName = $"langlab-{environment}-embedding",
                    Sku = new CognitiveServices.Inputs.SkuArgs
                    {
                        Name = config.Get("knowledgeEmbeddingSku") ?? "Standard",
                        Capacity = 1,
                    },
                    Properties = new CognitiveServices.Inputs.DeploymentPropertiesArgs
                    {
                        Model = new CognitiveServices.Inputs.DeploymentModelArgs
                        {
                            Format = "OpenAI",
                            Name = "text-embedding-3-small",
                            Version = "1",
                        },
                    },
                });
                embeddingName = embedding.Name;
            }
            knowledgeResources.Add(access);
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "Knowledge__CosmosEndpoint",
                Value = account.DocumentEndpoint,
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__EmbeddingProvider",
                Value = "AzureAI",
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__AzureAI__EmbeddingDimensions",
                Value = dimensions.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__AzureAI__EmbeddingModel",
                Value = embeddingName,
            });
        }
        var sharedTranslator = config.GetObject<SharedTranslator>("sharedTranslator");
        var provisionTranslator = config.GetBoolean("enableTranslator") ?? (environment == "dev" && sharedTranslator is null);
        if (provisionTranslator && sharedTranslator is not null)
        {
            throw new InvalidOperationException("Choose a shared Translator account or enableTranslator.");
        }
        if (provisionTranslator || sharedTranslator is not null)
        {
            var account = provisionTranslator ? new CognitiveServices.Account("translator", new CognitiveServices.AccountArgs
            {
                AccountName = $"tr-{namePrefix}",
                ResourceGroupName = resourceGroup.Name,
                Location = location,
                Kind = "TextTranslation",
                Sku = new CognitiveServices.Inputs.SkuArgs
                {
                    Name = "F0",
                },
                Properties = new CognitiveServices.Inputs.AccountPropertiesArgs
                {

                },
                Tags = commonTags,
            }) : null;
            var keys = CognitiveServices.ListAccountKeys.Invoke(new CognitiveServices.ListAccountKeysInvokeArgs
            {
                AccountName = account?.Name ?? Output.Create(sharedTranslator!.Name),
                ResourceGroupName = sharedTranslator is null ? resourceGroup.Name : sharedTranslator.ResourceGroup,
            });
            var key = new KeyVault.Secret("kv-secret-translator", new KeyVault.SecretArgs
            {
                ResourceGroupName = resourceGroup.Name,
                VaultName = keyVault.Name,
                SecretName = "translator-key",
                Properties = new KeyVault.Inputs.SecretPropertiesArgs
                {
                    Value = Output.CreateSecret(keys.Apply(k => k.Key1!)),
                },
            });
            apiSecrets.Add(new App.Inputs.SecretArgs
            {
                Name = "translator-key",
                KeyVaultUrl = key.Properties.Apply(p => p.SecretUriWithVersion!),
                Identity = appIdentity.Id,
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "Translation__Azure__Key",
                SecretRef = "translator-key",
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "Translation__Azure__Region",
                Value = sharedTranslator?.Region ?? location,
            });
        }
        var googleOidcClientId = config.Get("googleOidcClientId");
        var googleOidcClientSecret = config.GetSecret("googleOidcClientSecret");
        if (googleOidcClientId is not null || googleOidcClientSecret is not null)
        {
            if (string.IsNullOrWhiteSpace(googleOidcClientId) || googleOidcClientSecret is null)
                throw new InvalidOperationException("Set both langlab:googleOidcClientId and langlab:googleOidcClientSecret to enable Google sign-in.");

            const string secretName = "google-oidc-secret";
            var secret = new KeyVault.Secret("kv-secret-google-oidc", new KeyVault.SecretArgs
            {
                ResourceGroupName = resourceGroup.Name,
                VaultName = keyVault.Name,
                SecretName = secretName,
                Properties = new KeyVault.Inputs.SecretPropertiesArgs { Value = googleOidcClientSecret },
            });
            apiSecrets.Add(new App.Inputs.SecretArgs
            {
                Name = secretName,
                KeyVaultUrl = secret.Properties.Apply(p => p.SecretUriWithVersion!),
                Identity = appIdentity.Id,
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs { Name = "Oidc__Google__ClientId", Value = googleOidcClientId });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs { Name = "Oidc__Google__ClientSecret", SecretRef = secretName });
        }
        var stripeSecretKey = config.GetSecret("stripeSecretKey");
        var stripeWebhookSecret = config.GetSecret("stripeWebhookSecret");
        if (stripeSecretKey is not null || stripeWebhookSecret is not null)
        {
            if (stripeSecretKey is null || stripeWebhookSecret is null)
                throw new InvalidOperationException("Set both langlab:stripeSecretKey and langlab:stripeWebhookSecret to enable Stripe billing.");

            const string secretKeyName = "stripe-secret-key";
            var kvStripeSecretKey = new KeyVault.Secret("kv-secret-stripe-secret-key", new KeyVault.SecretArgs
            {
                ResourceGroupName = resourceGroup.Name,
                VaultName = keyVault.Name,
                SecretName = secretKeyName,
                Properties = new KeyVault.Inputs.SecretPropertiesArgs { Value = stripeSecretKey },
            });
            apiSecrets.Add(new App.Inputs.SecretArgs
            {
                Name = secretKeyName,
                KeyVaultUrl = kvStripeSecretKey.Properties.Apply(p => p.SecretUriWithVersion!),
                Identity = appIdentity.Id,
            });

            const string webhookSecretName = "stripe-webhook-secret";
            var kvStripeWebhookSecret = new KeyVault.Secret("kv-secret-stripe-webhook-secret", new KeyVault.SecretArgs
            {
                ResourceGroupName = resourceGroup.Name,
                VaultName = keyVault.Name,
                SecretName = webhookSecretName,
                Properties = new KeyVault.Inputs.SecretPropertiesArgs { Value = stripeWebhookSecret },
            });
            apiSecrets.Add(new App.Inputs.SecretArgs
            {
                Name = webhookSecretName,
                KeyVaultUrl = kvStripeWebhookSecret.Properties.Apply(p => p.SecretUriWithVersion!),
                Identity = appIdentity.Id,
            });

            apiEnv.Add(new App.Inputs.EnvironmentVarArgs { Name = "Billing__Provider", Value = "Stripe" });
            if (config.Get("stripePublishableKey") is { Length: > 0 } publishableKey)
                apiEnv.Add(new App.Inputs.EnvironmentVarArgs { Name = "Billing__Stripe__PublishableKey", Value = publishableKey });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs { Name = "Billing__Stripe__SecretKey", SecretRef = secretKeyName });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs { Name = "Billing__Stripe__WebhookSecret", SecretRef = webhookSecretName });
        }
        var googleProject = config.Get("googleTranslationProject");
        if (!string.IsNullOrEmpty(googleProject))
        {
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "Translation__Google__Project",
                Value = googleProject,
            });
            var googleKey = config.GetSecret("googleTranslationServiceAccountJson");
            if (googleKey is not null)
            {
                var secret = new KeyVault.Secret("kv-secret-google-translation", new KeyVault.SecretArgs
                {
                    ResourceGroupName = resourceGroup.Name,
                    VaultName = keyVault.Name,
                    SecretName = "google-translation-credentials",
                    Properties = new KeyVault.Inputs.SecretPropertiesArgs
                    {
                        Value = googleKey,
                    },
                });
                apiSecrets.Add(new App.Inputs.SecretArgs
                {
                    Name = "google-translation",
                    KeyVaultUrl = secret.Properties.Apply(p => p.SecretUriWithVersion!),
                    Identity = appIdentity.Id,
                });
                apiEnv.Add(new App.Inputs.EnvironmentVarArgs
                {
                    Name = "Translation__Google__ServiceAccountJson",
                    SecretRef = "google-translation",
                });
            }
        }
        if (!string.IsNullOrEmpty(azureOpenAiEndpoint))
        {
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__Provider",
                Value = "AzureAI",
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__AzureAI__Endpoint",
                Value = azureOpenAiEndpoint,
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__AzureAI__Model",
                Value = azureOpenAiDeployment,
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__AzureAI__Region",
                Value = azureOpenAiRegion,
            });
        }
        if (string.IsNullOrEmpty(azureOpenAiResourceId) && azureOpenAiApiKey is not null)
        {
            var openAiKeySecret = new KeyVault.Secret("kv-secret-azure-openai-key", new KeyVault.SecretArgs
            {
                ResourceGroupName = resourceGroup.Name,
                VaultName = keyVault.Name,
                SecretName = "azure-openai-key",
                Properties = new KeyVault.Inputs.SecretPropertiesArgs
                {
                    Value = azureOpenAiApiKey,
                },
            });
            apiSecrets.Add(new App.Inputs.SecretArgs
            {
                Name = "azure-openai-key",
                KeyVaultUrl = openAiKeySecret.Properties.Apply(p => p.SecretUriWithVersion!),
                Identity = appIdentity.Id,
            });
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "AI__AzureAI__ApiKey",
                SecretRef = "azure-openai-key",
            });
        }
        if (redis is not null)
        {
            apiEnv.Add(new App.Inputs.EnvironmentVarArgs
            {
                Name = "ConnectionStrings__Redis",
                Value = Output.Format($"{redis.HostName}:6380,ssl=True,abortConnect=False"),
            });
        }
        var apiApp = new App.ContainerApp("api", new App.ContainerAppArgs
        {
            ResourceGroupName = resourceGroup.Name,
            ContainerAppName = $"ca-{namePrefix}-api",
            Location = location,
            ManagedEnvironmentId = containerEnv.Id,
            Identity = new App.Inputs.ManagedServiceIdentityArgs
            {
                Type = App.ManagedServiceIdentityType.UserAssigned,
                UserAssignedIdentities = [appIdentity.Id],
            },
            Configuration = new App.Inputs.ConfigurationArgs
            {
                ActiveRevisionsMode = App.ActiveRevisionsMode.Single,
                Ingress = new App.Inputs.IngressArgs
                {
                    External = true,
                    TargetPort = 8080,
                    Transport = App.IngressTransportMethod.Auto,
                },
                Secrets = apiSecrets,
            },
            Template = new App.Inputs.TemplateArgs
            {
                Scale = new App.Inputs.ScaleArgs
                {
                    MinReplicas = minReplicas,
                    MaxReplicas = maxReplicas,
                },
                Containers = [
                    new App.Inputs.ContainerArgs
                    {
                    Name = "langlab-api",
                    Image = Output.Format($"{effectiveRegistryServer}/langlab-api:{apiImageTag}"),
                    Resources = new App.Inputs.ContainerResourcesArgs
                    {
                    Cpu = apiCpu,
                    Memory = apiMemory,
                    },
                    Env = apiEnv,
Probes = [
    new App.Inputs.ContainerAppProbeArgs
    {
    Type = "Liveness",
    HttpGet = new App.Inputs.ContainerAppProbeHttpGetArgs
    {
    Path = "/health/live",
    Port = 8080,
    },
    InitialDelaySeconds = 10,
    PeriodSeconds = 20,
    },
    new App.Inputs.ContainerAppProbeArgs
    {
    Type = "Readiness",
    HttpGet = new App.Inputs.ContainerAppProbeHttpGetArgs
    {
    Path = "/health/ready",
    Port = 8080,
    },
    InitialDelaySeconds = 10,
    PeriodSeconds = 15,
    },
],
                    },
                ],
            },
            Tags = commonTags,
        }, new CustomResourceOptions
        {
            DependsOn = [.. knowledgeResources, dataProtection.KvSecretsUserRole, sqlConnectionSecret, jwtSigningKeySecret],
        });
        var appIngressFqdn = Output.Unsecret(apiApp.Configuration.Apply(c => c?.Ingress?.Fqdn ?? ""));
        var monitoring = logAnalytics is not null && appInsights is not null ? new LangLabMonitoring("monitoring", new MonitoringArgs
        {
            Environment = environment,
            Location = location,
            ResourceGroupName = resourceGroup.Name,
            AppInsightsId = appInsights.Id,
            LogAnalyticsId = logAnalytics.Id,
            AlertEmail = alertEmail,
            SloErrorRateThresholdPercent = sloErrorRateThresholdPercent,
            SloP95LatencyMs = sloP95LatencyMs,
            Tags = commonTags,
        }) : null;
        return new Dictionary<string, object?>
        {
            ["resourceGroupName"] = resourceGroup.Name,
            ["containerRegistry"] = effectiveRegistryServer.ToOutput(),
            ["acrEnabled"] = enableAcr,
            ["redisEnabled"] = enableRedis,
            ["sqlFreeOfferEnabled"] = sqlUseFreeOffer,
            ["keyVaultUri"] = keyVault.Properties.Apply(p => p.VaultUri!),
            ["sqlServerName"] = sqlServer.Name,
            ["sqlServerFqdn"] = sqlServer.FullyQualifiedDomainName,
            ["sqlDatabaseName"] = sqlDatabase.Name,
            ["redisHostName"] = redis?.HostName ?? Output.Create("disabled-using-in-memory-cache"),
            ["storageAccountName"] = storageAccount.Name,
            ["appIdentityClientId"] = appIdentity.ClientId,
            ["apiAppName"] = apiApp.Name,
            ["apiFqdn"] = appIngressFqdn,
            ["webFqdn"] = appIngressFqdn,
            ["apiUrl"] = Output.Format($"https://{appIngressFqdn}"),
            ["webUrl"] = Output.Format($"https://{appIngressFqdn}"),
            ["appUrl"] = Output.Format($"https://{appIngressFqdn}"),
            ["monitoringActionGroupId"] = monitoring?.ActionGroupId ?? Output.Create(""),
            ["monitoringAlertRuleIds"] = monitoring?.AlertRuleIds ?? Output.Create(Array.Empty<string>()),
            ["protectionLockIds"] = dataProtection.LockIds,
        };
    }
}
