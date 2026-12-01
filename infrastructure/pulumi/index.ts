import * as pulumi from "@pulumi/pulumi";
import * as app from "@pulumi/azure-native/app";
import * as authorization from "@pulumi/azure-native/authorization";
import * as cache from "@pulumi/azure-native/cache";
import * as containerregistry from "@pulumi/azure-native/containerregistry";
import * as insights from "@pulumi/azure-native/insights";
import * as keyvault from "@pulumi/azure-native/keyvault";
import * as operationalinsights from "@pulumi/azure-native/operationalinsights";
import * as resources from "@pulumi/azure-native/resources";
import * as sql from "@pulumi/azure-native/sql";
import * as storage from "@pulumi/azure-native/storage";

const config = new pulumi.Config("langlab");
const azureConfig = new pulumi.Config("azure-native");

const environment = config.require("environment");
const location = azureConfig.get("location") ?? "westeurope";
const apiImageTag = config.get("apiImageTag") ?? "latest";
const webImageTag = config.get("webImageTag") ?? "latest";
const sqlSkuName = config.get("sqlSkuName") ?? "Basic";
const redisCapacity = config.getNumber("redisCapacity") ?? 0;
const minReplicas = config.getNumber("minReplicas") ?? 1;
const maxReplicas = config.getNumber("maxReplicas") ?? 2;

// Runtime secrets MUST be set via `pulumi config set --secret`, never committed to git.
const sqlAdminLogin = config.get("sqlAdminLogin") ?? "langlabadmin";
const sqlAdminPassword = config.requireSecret("sqlAdminPassword");
const jwtSigningKey = config.requireSecret("jwtSigningKey");

const namePrefix = `langlab-${environment}`;
const compactPrefix = `langlab${environment}`.replace(/[^a-z0-9]/gi, "").toLowerCase();

const commonTags: Record<string, string> = {
  project: "LangLab",
  environment,
  managedBy: "pulumi",
  dataResidency: "EU",
};

const clientConfig = authorization.getClientConfigOutput();

const resourceGroup = new resources.ResourceGroup("rg", {
  resourceGroupName: `rg-${namePrefix}`,
  location,
  tags: commonTags,
});

const logAnalytics = new operationalinsights.Workspace("logs", {
  resourceGroupName: resourceGroup.name,
  workspaceName: `log-${namePrefix}`,
  location,
  sku: { name: "PerGB2018" },
  retentionInDays: 30,
  tags: commonTags,
});

const appInsights = new insights.Component("insights", {
  resourceGroupName: resourceGroup.name,
  resourceName: `appi-${namePrefix}`,
  location,
  applicationType: "web",
  kind: "web",
  workspaceResourceId: logAnalytics.id,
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

const registry = new containerregistry.Registry("acr", {
  resourceGroupName: resourceGroup.name,
  registryName: `acr${compactPrefix}`,
  location,
  sku: { name: "Basic" },
  adminUserEnabled: false,
  tags: commonTags,
});

const sqlServer = new sql.Server("sql", {
  resourceGroupName: resourceGroup.name,
  serverName: `sql-${namePrefix}`,
  location,
  administratorLogin: sqlAdminLogin,
  administratorLoginPassword: sqlAdminPassword,
  minimalTlsVersion: "1.2",
  publicNetworkAccess: "Enabled",
  tags: commonTags,
});

const sqlDatabase = new sql.Database("sqldb", {
  resourceGroupName: resourceGroup.name,
  serverName: sqlServer.name,
  databaseName: "LangLab",
  location,
  sku: { name: sqlSkuName },
  tags: commonTags,
});

const redis = new cache.Redis("redis", {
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
});

const storageAccount = new storage.StorageAccount("storage", {
  resourceGroupName: resourceGroup.name,
  accountName: `st${compactPrefix}`,
  location,
  sku: { name: storage.SkuName.Standard_LRS },
  kind: storage.Kind.StorageV2,
  minimumTlsVersion: storage.MinimumTlsVersion.TLS1_2,
  allowBlobPublicAccess: false,
  tags: commonTags,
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

const sqlConnectionString = pulumi.interpolate`Server=tcp:${sqlServer.fullyQualifiedDomainName},1433;Initial Catalog=${sqlDatabase.name};User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;`;

const apiApp = new app.ContainerApp("api", {
  resourceGroupName: resourceGroup.name,
  containerAppName: `ca-${namePrefix}-api`,
  location,
  managedEnvironmentId: containerEnv.id,
  identity: { type: app.ManagedServiceIdentityType.SystemAssigned },
  configuration: {
    activeRevisionsMode: app.ActiveRevisionsMode.Single,
    ingress: {
      external: true,
      targetPort: 8080,
      transport: app.IngressTransportMethod.Auto,
    },
    secrets: [
      { name: "sql-connection", value: sqlConnectionString },
      { name: "jwt-signing-key", value: jwtSigningKey },
    ],
  },
  template: {
    scale: { minReplicas, maxReplicas },
    containers: [
      {
        name: "langlab-api",
        image: pulumi.interpolate`${registry.loginServer}/langlab-api:${apiImageTag}`,
        resources: { cpu: 0.5, memory: "1Gi" },
        env: [
          { name: "ASPNETCORE_ENVIRONMENT", value: environment === "prod" ? "Production" : "Staging" },
          { name: "ConnectionStrings__DefaultConnection", secretRef: "sql-connection" },
          { name: "Jwt__SigningKey", secretRef: "jwt-signing-key" },
          { name: "APPLICATIONINSIGHTS_CONNECTION_STRING", value: appInsights.connectionString },
        ],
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
});

const webApp = new app.ContainerApp("web", {
  resourceGroupName: resourceGroup.name,
  containerAppName: `ca-${namePrefix}-web`,
  location,
  managedEnvironmentId: containerEnv.id,
  configuration: {
    activeRevisionsMode: app.ActiveRevisionsMode.Single,
    ingress: {
      external: true,
      targetPort: 80,
      transport: app.IngressTransportMethod.Auto,
    },
  },
  template: {
    scale: { minReplicas, maxReplicas },
    containers: [
      {
        name: "langlab-web",
        image: pulumi.interpolate`${registry.loginServer}/langlab-web:${webImageTag}`,
        resources: { cpu: 0.25, memory: "0.5Gi" },
      },
    ],
  },
  tags: commonTags,
});

export const resourceGroupName = resourceGroup.name;
export const acrLoginServer = registry.loginServer;
export const keyVaultUri = keyVault.properties.vaultUri;
export const sqlServerFqdn = sqlServer.fullyQualifiedDomainName;
export const redisHostName = redis.hostName;
export const storageAccountName = storageAccount.name;
export const apiFqdn = apiApp.configuration.apply((c) => c?.ingress?.fqdn ?? "");
export const webFqdn = webApp.configuration.apply((c) => c?.ingress?.fqdn ?? "");
