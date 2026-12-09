import * as cosmosdb from "@pulumi/azure-native/cosmosdb";
import * as cognitiveservices from "@pulumi/azure-native/cognitiveservices";
import * as pulumi from "@pulumi/pulumi";
import * as app from "@pulumi/azure-native/app";
import * as applicationinsights from "@pulumi/azure-native/applicationinsights";
import * as authorization from "@pulumi/azure-native/authorization";
import * as containerregistry from "@pulumi/azure-native/containerregistry";
import * as keyvault from "@pulumi/azure-native/keyvault";
import * as managedidentity from "@pulumi/azure-native/managedidentity";
import * as operationalinsights from "@pulumi/azure-native/operationalinsights";
import * as redisCache from "@pulumi/azure-native/redis";
import * as resources from "@pulumi/azure-native/resources";
import * as sql from "@pulumi/azure-native/sql";
import * as storage from "@pulumi/azure-native/storage";
import * as inputTypes from "@pulumi/azure-native/types/input";
import { LangLabDataProtection } from "./components/data-protection";
import { LangLabMonitoring } from "./components/monitoring";

const config = new pulumi.Config("langlab");
const azureConfig = new pulumi.Config("azure-native");

const environment = config.require("environment");
const location = azureConfig.get("location") ?? "westeurope";
const sqlLocation = config.get("sqlLocation") ?? location;
const containerRegistryServer = config.get("containerRegistryServer") ?? "ghcr.io/dellik95";
const apiImageTag = config.get("apiImageTag") ?? "latest";

// Free-tier / Ultra-low-cost FinOps toggles (Redis & ACR are OFF by default)
const enableRedis = config.getBoolean("enableRedis") ?? false;
const enableAcr = config.getBoolean("enableAcr") ?? false;
const enableMonitoring = config.getBoolean("enableMonitoring") ?? true;
const requireEmailVerification = config.getBoolean("requireEmailVerification") ?? false;
const sqlUseFreeOffer = config.getBoolean("sqlUseFreeOffer") ?? true;
const sqlSkuName = config.get("sqlSkuName") ?? "GP_S_Gen5";
const sqlAutoPauseDelayMinutes = config.getNumber("sqlAutoPauseDelayMinutes") ?? 60;
const sqlBackupRetentionDays = config.getNumber("sqlBackupRetentionDays") ?? (environment === "prod" ? 35 : 7);
const blobRetentionDays = config.getNumber("blobRetentionDays") ?? (environment === "prod" ? 30 : 7);
const enableDeletionLocks = config.getBoolean("enableDeletionLocks") ?? (environment === "prod");
const redisCapacity = config.getNumber("redisCapacity") ?? 0;

// Scale-to-zero Consumption Container App defaults (180k vCPU-s & 2M reqs/month FREE)
// Unified monolith container serves both ASP.NET Core API and Angular SPA from wwwroot (no Nginx container).
const minReplicas = config.getNumber("minReplicas") ?? 0;
const maxReplicas = config.getNumber("maxReplicas") ?? (environment === "prod" ? 3 : 2);
const apiCpu = config.getNumber("apiCpu") ?? 0.25;
const apiMemory = config.get("apiMemory") ?? "0.5Gi";
const logDailyQuotaGb = config.getNumber("logDailyQuotaGb") ?? 0.1;

// SLO Alerting defaults (shared across dev, staging & prod)
const alertEmail = config.get("alertEmail") ?? `ops-${environment}@langlab.local`;
const sloErrorRateThresholdPercent = config.getNumber("sloErrorRateThresholdPercent") ?? 1;
const sloP95LatencyMs = config.getNumber("sloP95LatencyMs") ?? 1000;

// Runtime secrets MUST be set via `pulumi config set --secret`, never committed to git.
// Stored in Azure Key Vault and referenced by Container App via User-Assigned Managed Identity.
const sqlAdminLogin = config.get("sqlAdminLogin") ?? "langlabadmin";
const sqlServerCustomName = config.get("sqlServerName");
const sqlAdminPassword = config.requireSecret("sqlAdminPassword");
const jwtSigningKey = config.requireSecret("jwtSigningKey");

// Azure OpenAI: prefer passwordless DefaultAzureCredential via azureOpenAiResourceId RBAC;
// optional azureOpenAiApiKey is supported only as a fallback when RBAC resource ID is not provided.
const azureOpenAiEndpoint = config.get("azureOpenAiEndpoint") ?? "";
const azureOpenAiDeployment = config.get("azureOpenAiDeployment") ?? "gpt-4.1-nano";
const azureOpenAiRegion = config.get("azureOpenAiRegion") ?? "swedencentral";
const azureOpenAiResourceId = config.get("azureOpenAiResourceId");
const azureOpenAiApiKey = config.getSecret("azureOpenAiApiKey");
const publicAppBaseUrl = config.get("publicAppBaseUrl");

const namePrefix = `langlab-${environment}`;
const compactPrefix = `langlab${environment}`.replace(/[^a-z0-9]/gi, "").toLowerCase();

const commonTags: Record<string, string> = {
  project: "LangLab",
  environment,
  managedBy: "pulumi",
  dataResidency: "EU",
  finOpsTier: "free-first",
};

const clientConfig = authorization.getClientConfigOutput();

const resourceGroup = new resources.ResourceGroup("rg", {
  resourceGroupName: `rg-${namePrefix}`,
  location,
  tags: commonTags,
});

// User-Assigned Managed Identity for the monolith app (enables Key Vault secret refs + DefaultAzureCredential for OpenAI & Storage)
const appIdentity = new managedidentity.UserAssignedIdentity("app-identity", {
  resourceGroupName: resourceGroup.name,
  resourceName: `id-${namePrefix}-app`,
  location,
  tags: commonTags,
});

// Log Analytics Workspace: 30-day free retention + 0.1 GB/day cap (~3 GB/mo < 5 GB/mo free tier)
const logAnalytics = new operationalinsights.Workspace("logs", {
  resourceGroupName: resourceGroup.name,
  workspaceName: `log-${namePrefix}`,
  location,
  sku: { name: "PerGB2018" },
  retentionInDays: 30,
  workspaceCapping: {
    dailyQuotaGb: logDailyQuotaGb,
  },
  tags: commonTags,
});

const appInsights = new applicationinsights.Component("insights", {
  resourceGroupName: resourceGroup.name,
  resourceName: `appi-${namePrefix}`,
  location,
  applicationType: "web",
  kind: "web",
  workspaceResourceId: logAnalytics.id,
  samplingPercentage: 50,
  retentionInDays: 30,
  tags: commonTags,
});

const keyVault = new keyvault.Vault("kv", {
  resourceGroupName: resourceGroup.name,
  vaultName: `kv-${compactPrefix}`,
  location,
  properties: {
    tenantId: clientConfig.tenantId,
    enableRbacAuthorization: true,
    enableSoftDelete: true,
    softDeleteRetentionInDays: 90,
    enablePurgeProtection: environment === "prod" ? true : undefined,
    sku: {
      family: "A",
      name: keyvault.SkuName.Standard,
    },
  },
  tags: commonTags,
});

// Optional ACR (disabled by default to save ~$5/month — defaults to free ghcr.io)
const registry = enableAcr
  ? new containerregistry.Registry("acr", {
      resourceGroupName: resourceGroup.name,
      registryName: `acr${compactPrefix}`,
      location,
      sku: { name: "Basic" },
      adminUserEnabled: false,
      tags: commonTags,
    })
  : undefined;

const effectiveRegistryServer: pulumi.Input<string> = registry
  ? registry.loginServer
  : containerRegistryServer;

const sqlServer = new sql.Server("sql", {
  resourceGroupName: resourceGroup.name,
  serverName: sqlServerCustomName ?? `sql-${namePrefix}`,
  location: sqlLocation,
  administratorLogin: sqlAdminLogin,
  administratorLoginPassword: sqlAdminPassword,
  minimalTlsVersion: "1.2",
  publicNetworkAccess: "Enabled",
  tags: commonTags,
});

// Allow Azure services (Container Apps & GitHub Migrator) to reach SQL Server over TLS 1.2
new sql.FirewallRule("sql-allow-azure", {
  resourceGroupName: resourceGroup.name,
  serverName: sqlServer.name,
  firewallRuleName: "AllowAllWindowsAzureIps",
  startIpAddress: "0.0.0.0",
  endIpAddress: "0.0.0.0",
});

// Azure SQL Database: Free Offer Serverless by default (100k vCore-s & 32 GB FREE/month, auto-pauses after 60m)
const sqlDatabase = new sql.Database("sqldb", {
  resourceGroupName: resourceGroup.name,
  serverName: sqlServer.name,
  databaseName: "LangLab",
  location: sqlLocation,
  sku: sqlUseFreeOffer
    ? {
        name: "GP_S_Gen5",
        tier: "GeneralPurpose",
        family: "Gen5",
        capacity: 1,
      }
    : { name: sqlSkuName },
  autoPauseDelay: sqlUseFreeOffer ? sqlAutoPauseDelayMinutes : undefined,
  minCapacity: sqlUseFreeOffer ? 0.5 : undefined,
  useFreeLimit: sqlUseFreeOffer ? true : undefined,
  freeLimitExhaustionBehavior: sqlUseFreeOffer
    ? sql.FreeLimitExhaustionBehavior.AutoPause
    : undefined,
  zoneRedundant: false,
  tags: commonTags,
});

// Optional Azure Cache for Redis (OFF by default; saves ~$16+/mo; API uses IMemoryCache)
const redis = enableRedis
  ? new redisCache.Redis("redis", {
      resourceGroupName: resourceGroup.name,
      name: `redis-${namePrefix}`,
      location,
      minimumTlsVersion: "1.2",
      enableNonSslPort: false,
      sku: {
        name: "Basic",
        family: "C",
        capacity: redisCapacity,
      },
      tags: commonTags,
    })
  : undefined;

const storageAccount = new storage.StorageAccount("storage", {
  resourceGroupName: resourceGroup.name,
  accountName: `st${compactPrefix}`,
  location,
  sku: { name: storage.SkuName.Standard_LRS },
  kind: storage.Kind.StorageV2,
  accessTier: storage.AccessTier.Hot,
  minimumTlsVersion: storage.MinimumTlsVersion.TLS1_2,
  allowBlobPublicAccess: false,
  enableHttpsTrafficOnly: true,
  tags: commonTags,
});

new storage.BlobContainer("tts-audio", {
  resourceGroupName: resourceGroup.name,
  accountName: storageAccount.name,
  containerName: "tts",
  publicAccess: storage.PublicAccess.None,
});

// Data protection, PITR/LTR backups, least-privilege RBAC (Key Vault, Storage, OpenAI, ACR) & prod CanNotDelete locks (#91)
const dataProtection = new LangLabDataProtection("data-protection", {
  environment,
  resourceGroupName: resourceGroup.name,
  sqlServerName: sqlServer.name,
  sqlDatabaseName: sqlDatabase.name,
  sqlServerId: sqlServer.id,
  sqlBackupRetentionDays,
  storageAccountName: storageAccount.name,
  storageAccountId: storageAccount.id,
  blobRetentionDays,
  keyVaultId: keyVault.id,
  apiPrincipalId: appIdentity.principalId,
  acrId: registry?.id,
  azureOpenAiResourceId,
  enableDeletionLocks,
});

// Store runtime secrets in Azure Key Vault (Container App references them via Managed Identity keyVaultUrl)
const sqlConnectionString = pulumi.interpolate`Server=tcp:${sqlServer.fullyQualifiedDomainName},1433;Initial Catalog=${sqlDatabase.name};User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;`;

const sqlConnectionSecret = new keyvault.Secret("kv-secret-sql-connection", {
  resourceGroupName: resourceGroup.name,
  vaultName: keyVault.name,
  secretName: "sql-connection",
  properties: {
    value: sqlConnectionString,
  },
});

const jwtSigningKeySecret = new keyvault.Secret("kv-secret-jwt-signing-key", {
  resourceGroupName: resourceGroup.name,
  vaultName: keyVault.name,
  secretName: "jwt-signing-key",
  properties: {
    value: jwtSigningKey,
  },
});

const sharedKeys = operationalinsights.getSharedKeysOutput({
  resourceGroupName: resourceGroup.name,
  workspaceName: logAnalytics.name,
});

const containerEnv = new app.ManagedEnvironment("cae", {
  resourceGroupName: resourceGroup.name,
  environmentName: `cae-${namePrefix}`,
  location,
  appLogsConfiguration: {
    destination: "log-analytics",
    logAnalyticsConfiguration: {
      customerId: logAnalytics.customerId,
      sharedKey: sharedKeys.primarySharedKey,
    },
  },
  tags: commonTags,
});

const apiSecrets: inputTypes.app.SecretArgs[] = [
  {
    name: "sql-connection",
    keyVaultUrl: sqlConnectionSecret.properties.secretUriWithVersion,
    identity: appIdentity.id,
  },
  {
    name: "jwt-signing-key",
    keyVaultUrl: jwtSigningKeySecret.properties.secretUriWithVersion,
    identity: appIdentity.id,
  },
];

const aspNetCoreEnvironment =
  environment === "prod"
    ? "Production"
    : environment === "staging"
      ? "Staging"
      : "Development";

const effectivePublicAppBaseUrl: pulumi.Input<string> =
  publicAppBaseUrl ?? pulumi.interpolate`https://ca-${namePrefix}-api.${containerEnv.defaultDomain}`;

const apiEnv: inputTypes.app.EnvironmentVarArgs[] = [
  { name: "ASPNETCORE_ENVIRONMENT", value: aspNetCoreEnvironment },
  { name: "AZURE_CLIENT_ID", value: appIdentity.clientId },
  { name: "OTEL_SERVICE_NAME", value: `langlab-api-${environment}` },
  { name: "ConnectionStrings__DefaultConnection", secretRef: "sql-connection" },
  { name: "Jwt__SigningKey", secretRef: "jwt-signing-key" },
  { name: "PublicApp__BaseUrl", value: effectivePublicAppBaseUrl },
  { name: "Registration__RequireEmailVerification", value: String(requireEmailVerification) },
  { name: "APPLICATIONINSIGHTS_CONNECTION_STRING", value: appInsights.connectionString },
  { name: "KeyVault__Uri", value: keyVault.properties.vaultUri },
  { name: "Storage__AccountName", value: storageAccount.name },
  { name: "DataRetention__AiTranslationHistoryDays", value: "180" },
  { name: "DataRetention__PronunciationAudioDays", value: "30" },
  { name: "DataRetention__DataExportArchiveDays", value: "7" },
  { name: "DataRetention__SecurityAuditLogDays", value: "365" },
];

const knowledgeResources: pulumi.Resource[] = [];
if (config.getBoolean("enableKnowledgeVectors")) {
  const serverless = config.getBoolean("knowledgeServerless") ?? false;
  const account = new cosmosdb.DatabaseAccount("knowledge-account", {
    accountName: config.get("knowledgeAccountName") ?? pulumi.interpolate`llknowledge${environment}${clientConfig.subscriptionId.apply(id => id.slice(0, 8))}`,
    resourceGroupName: resourceGroup.name,
    location,
    locations: [{ locationName: location, failoverPriority: 0 }],
    databaseAccountOfferType: "Standard",
    kind: "GlobalDocumentDB",
    capabilities: [{ name: "EnableNoSQLVectorSearch" }, ...(serverless ? [{ name: "EnableServerless" }] : [])],
    enableFreeTier: !serverless,
    disableLocalAuth: true,
    tags: commonTags,
  });
  const database = new cosmosdb.SqlResourceSqlDatabase("knowledge-db", {
    resourceGroupName: resourceGroup.name, accountName: account.name,
    databaseName: "langlab", resource: { id: "langlab" },
  });
  const container = new cosmosdb.SqlResourceSqlContainer("knowledge-chunks", {
    resourceGroupName: resourceGroup.name, accountName: account.name, databaseName: database.name,
    containerName: "knowledge", options: serverless ? undefined : { throughput: 400 },
    resource: {
      id: "knowledge", partitionKey: { paths: ["/id"], kind: "Hash", version: 2 },
      vectorEmbeddingPolicy: { vectorEmbeddings: [{ path: "/embedding", dataType: "float32", distanceFunction: "cosine", dimensions: 1536 }] },
      indexingPolicy: { automatic: true, indexingMode: "consistent", includedPaths: [{ path: "/*" }],
        excludedPaths: [{ path: "/embedding/*" }], vectorIndexes: [{ path: "/embedding", type: "quantizedFlat" }] },
    },
  });
  const access = new cosmosdb.SqlResourceSqlRoleAssignment("knowledge-access", {
    resourceGroupName: resourceGroup.name, accountName: account.name, principalId: appIdentity.principalId,
    roleDefinitionId: pulumi.interpolate`${account.id}/sqlRoleDefinitions/00000000-0000-0000-0000-000000000002`,
    scope: pulumi.interpolate`${account.id}/dbs/langlab/colls/knowledge`,
  }, { dependsOn: [container] });
  let embeddingName: pulumi.Input<string> | undefined = config.get("knowledgeEmbeddingDeployment");
  if (!embeddingName) {
    const parts = azureOpenAiResourceId?.match(/\/resourceGroups\/([^/]+)\/providers\/Microsoft.CognitiveServices\/accounts\/([^/]+)$/i);
    if (!parts || !azureOpenAiEndpoint) throw new Error("Knowledge vectors require the Azure OpenAI account and endpoint.");
    const embedding = new cognitiveservices.Deployment("knowledge-embedding", {
      resourceGroupName: parts[1], accountName: parts[2], deploymentName: `langlab-${environment}-embedding`,
      sku: { name: config.get("knowledgeEmbeddingSku") ?? "Standard", capacity: 1 },
      properties: { model: { format: "OpenAI", name: "text-embedding-3-small", version: "1" } },
    });
    embeddingName = embedding.name;
  }
  knowledgeResources.push(access);
  apiEnv.push({ name: "Knowledge__CosmosEndpoint", value: account.documentEndpoint },
    { name: "Knowledge__EmbeddingDeployment", value: embeddingName });
}

// A stack may consume the F0 account provisioned by another LangLab stack.
const sharedTranslator = config.getObject<{ name: string; resourceGroup: string; region: string }>("sharedTranslator");
const provisionTranslator = config.getBoolean("enableTranslator") ?? (environment === "dev" && !sharedTranslator);
if (provisionTranslator && sharedTranslator) {
  throw new Error("Choose a shared Translator account or enableTranslator.");
}
if (provisionTranslator || sharedTranslator) {
  const account = provisionTranslator ? new cognitiveservices.Account("translator", {
    accountName: `tr-${namePrefix}`,
    resourceGroupName: resourceGroup.name,
    location,
    kind: "TextTranslation",
    sku: { name: "F0" },
    properties: {},
    tags: commonTags,
  }) : undefined;
  const keys = cognitiveservices.listAccountKeysOutput({
    accountName: account?.name ?? sharedTranslator!.name,
    resourceGroupName: sharedTranslator?.resourceGroup ?? resourceGroup.name,
  });
  const key = new keyvault.Secret("kv-secret-translator", {
    resourceGroupName: resourceGroup.name,
    vaultName: keyVault.name,
    secretName: "translator-key",
    properties: { value: pulumi.secret(keys.key1) },
  });
  apiSecrets.push({ name: "translator-key", keyVaultUrl: key.properties.secretUriWithVersion, identity: appIdentity.id });
  apiEnv.push({ name: "Translation__Azure__Key", secretRef: "translator-key" },
    { name: "Translation__Azure__Region", value: sharedTranslator?.region ?? location });
}

const googleProject = config.get("googleTranslationProject");
if (googleProject) {
  apiEnv.push({ name: "Translation__Google__Project", value: googleProject });
  const googleKey = config.getSecret("googleTranslationServiceAccountJson");
  if (googleKey) {
    const secret = new keyvault.Secret("kv-secret-google-translation", {
      resourceGroupName: resourceGroup.name,
      vaultName: keyVault.name,
      secretName: "google-translation-credentials",
      properties: { value: googleKey },
    });
    apiSecrets.push({ name: "google-translation", keyVaultUrl: secret.properties.secretUriWithVersion, identity: appIdentity.id });
    apiEnv.push({ name: "Translation__Google__ServiceAccountJson", secretRef: "google-translation" });
  }
}

if (azureOpenAiEndpoint) {
  apiEnv.push({ name: "Ai__Provider", value: "AzureOpenAI" });
  apiEnv.push({ name: "Ai__AzureOpenAI__Endpoint", value: azureOpenAiEndpoint });
  apiEnv.push({ name: "Ai__AzureOpenAI__DeploymentName", value: azureOpenAiDeployment });
  apiEnv.push({ name: "Ai__AzureOpenAI__Region", value: azureOpenAiRegion });
}

// Only wire an API key if passwordless RBAC resource ID is not configured
if (!azureOpenAiResourceId && azureOpenAiApiKey) {
  const openAiKeySecret = new keyvault.Secret("kv-secret-azure-openai-key", {
    resourceGroupName: resourceGroup.name,
    vaultName: keyVault.name,
    secretName: "azure-openai-key",
    properties: {
      value: azureOpenAiApiKey,
    },
  });
  apiSecrets.push({
    name: "azure-openai-key",
    keyVaultUrl: openAiKeySecret.properties.secretUriWithVersion,
    identity: appIdentity.id,
  });
  apiEnv.push({ name: "Ai__AzureOpenAI__ApiKey", secretRef: "azure-openai-key" });
}

if (redis) {
  apiEnv.push({
    name: "ConnectionStrings__Redis",
    value: pulumi.interpolate`${redis.hostName}:6380,ssl=True,abortConnect=False`,
  });
}

// Single monolith Container App serving both ASP.NET Core API and Angular SPA (wwwroot)
const apiApp = new app.ContainerApp(
  "api",
  {
    resourceGroupName: resourceGroup.name,
    containerAppName: `ca-${namePrefix}-api`,
    location,
    managedEnvironmentId: containerEnv.id,
    identity: {
      type: app.ManagedServiceIdentityType.UserAssigned,
      userAssignedIdentities: [appIdentity.id],
    },
    configuration: {
      activeRevisionsMode: app.ActiveRevisionsMode.Single,
      ingress: {
        external: true,
        targetPort: 8080,
        transport: app.IngressTransportMethod.Auto,
      },
      secrets: apiSecrets,
    },
    template: {
      scale: { minReplicas, maxReplicas },
      containers: [
        {
          name: "langlab-api",
          image: pulumi.interpolate`${effectiveRegistryServer}/langlab-api:${apiImageTag}`,
          resources: { cpu: apiCpu, memory: apiMemory },
          env: apiEnv,
          probes: [
            {
              type: app.Type.Liveness,
              httpGet: { path: "/health/live", port: 8080 },
              initialDelaySeconds: 10,
              periodSeconds: 20,
            },
            {
              type: app.Type.Readiness,
              httpGet: { path: "/health/ready", port: 8080 },
              initialDelaySeconds: 10,
              periodSeconds: 15,
            },
          ],
        },
      ],
    },
    tags: commonTags,
  },
  {
    dependsOn: [...knowledgeResources, dataProtection.kvSecretsUserRole, sqlConnectionSecret, jwtSigningKeySecret],
  }
);

const appIngressFqdn = pulumi.unsecret(apiApp.configuration.apply((c) => c?.ingress?.fqdn ?? ""));

// Shared Azure Monitor SLO alerts & Action Group for dev, staging, and prod (#92)
const monitoring = enableMonitoring
  ? new LangLabMonitoring("monitoring", {
      environment,
      location,
      resourceGroupName: resourceGroup.name,
      appInsightsId: appInsights.id,
      logAnalyticsId: logAnalytics.id,
      alertEmail,
      sloErrorRateThresholdPercent,
      sloP95LatencyMs,
      tags: commonTags,
    })
  : undefined;

// Non-secret outputs only (zero secrets exported in stack state)
export const resourceGroupName = resourceGroup.name;
export const containerRegistry = effectiveRegistryServer;
export const acrEnabled = enableAcr;
export const redisEnabled = enableRedis;
export const sqlFreeOfferEnabled = sqlUseFreeOffer;
export const keyVaultUri = keyVault.properties.vaultUri;
export const sqlServerName = sqlServer.name;
export const sqlServerFqdn = sqlServer.fullyQualifiedDomainName;
export const sqlDatabaseName = sqlDatabase.name;
export const redisHostName = redis ? redis.hostName : pulumi.output("disabled-using-in-memory-cache");
export const storageAccountName = storageAccount.name;
export const appIdentityClientId = appIdentity.clientId;
export const apiAppName = apiApp.name;
export const apiFqdn = appIngressFqdn;
export const webFqdn = appIngressFqdn;
export const apiUrl = pulumi.interpolate`https://${appIngressFqdn}`;
export const webUrl = pulumi.interpolate`https://${appIngressFqdn}`;
export const appUrl = pulumi.interpolate`https://${appIngressFqdn}`;
export const monitoringActionGroupId = monitoring ? monitoring.actionGroupId : pulumi.output("");
export const monitoringAlertRuleIds = monitoring ? monitoring.alertRuleIds : pulumi.output<string[]>([]);
export const protectionLockIds = dataProtection.lockIds;
