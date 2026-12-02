import * as pulumi from "@pulumi/pulumi";
import * as authorization from "@pulumi/azure-native/authorization";
import * as sql from "@pulumi/azure-native/sql";
import * as storage from "@pulumi/azure-native/storage";

export interface DataProtectionArgs {
  environment: string;
  resourceGroupName: pulumi.Input<string>;
  sqlServerName: pulumi.Input<string>;
  sqlDatabaseName: pulumi.Input<string>;
  sqlServerId: pulumi.Input<string>;
  sqlBackupRetentionDays: number;
  storageAccountName: pulumi.Input<string>;
  storageAccountId: pulumi.Input<string>;
  blobRetentionDays: number;
  keyVaultId: pulumi.Input<string>;
  apiPrincipalId: pulumi.Input<string>;
  acrId?: pulumi.Input<string>;
  azureOpenAiResourceId?: pulumi.Input<string>;
  enableDeletionLocks: boolean;
}

// Well-known Azure built-in RBAC Role Definition IDs (least privilege)
const ROLE_KEY_VAULT_SECRETS_USER = "4633458b-17de-408a-b874-0445c86b69e6";
const ROLE_STORAGE_BLOB_DATA_CONTRIBUTOR = "ba92f5b4-2d11-453d-a403-e96b0029c9fe";
const ROLE_ACR_PULL = "7f951dda-4ed3-4680-a7ca-43fe172d538d";
const ROLE_COGNITIVE_SERVICES_OPENAI_USER = "5e0bd9bd-7b93-4f28-af87-19fc36ad61bd";

export class LangLabDataProtection extends pulumi.ComponentResource {
  public readonly lockIds: pulumi.Output<string[]>;
  public readonly kvSecretsUserRole: authorization.RoleAssignment;

  constructor(name: string, args: DataProtectionArgs, opts?: pulumi.ComponentResourceOptions) {
    super("langlab:infra:DataProtection", name, {}, opts);

    const clientConfig = authorization.getClientConfigOutput();
    const childOpts: pulumi.CustomResourceOptions = { parent: this };

    // 1. Azure SQL Point-in-Time Restore (PITR) Short-Term Backup Retention
    // Transaction log backups run every 5–10 minutes automatically -> guarantees RPO <= 1h.
    new sql.BackupShortTermRetentionPolicy(
      `${name}-sql-pitr`,
      {
        resourceGroupName: args.resourceGroupName,
        serverName: args.sqlServerName,
        databaseName: args.sqlDatabaseName,
        policyName: "default",
        retentionDays: args.sqlBackupRetentionDays,
        diffBackupIntervalInHours: 12,
      },
      childOpts
    );

    // 2. Azure SQL Long-Term Retention (LTR) — enabled in prod for DR compliance, minimal cost
    if (args.environment === "prod") {
      new sql.LongTermRetentionPolicy(
        `${name}-sql-ltr`,
        {
          resourceGroupName: args.resourceGroupName,
          serverName: args.sqlServerName,
          databaseName: args.sqlDatabaseName,
          policyName: "default",
          weeklyRetention: "P4W",
          monthlyRetention: "P3M",
          yearlyRetention: "PT0S",
          weekOfYear: 1,
        },
        childOpts
      );
    }

    // 3. Azure Storage Blob Data Protection (soft-delete + versioning in prod)
    new storage.BlobServiceProperties(
      `${name}-blob-protection`,
      {
        resourceGroupName: args.resourceGroupName,
        accountName: args.storageAccountName,
        blobServicesName: "default",
        isVersioningEnabled: args.environment === "prod",
        deleteRetentionPolicy: {
          enabled: true,
          days: args.blobRetentionDays,
        },
        containerDeleteRetentionPolicy: {
          enabled: true,
          days: args.blobRetentionDays,
        },
      },
      childOpts
    );

    // 4. Least-privilege Managed Identity RBAC for App Container App (zero static keys)
    this.kvSecretsUserRole = new authorization.RoleAssignment(
      `${name}-api-kv-secrets-user`,
      {
        scope: args.keyVaultId,
        principalId: args.apiPrincipalId,
        principalType: authorization.PrincipalType.ServicePrincipal,
        roleDefinitionId: pulumi.interpolate`/subscriptions/${clientConfig.subscriptionId}/providers/Microsoft.Authorization/roleDefinitions/${ROLE_KEY_VAULT_SECRETS_USER}`,
      },
      childOpts
    );

    new authorization.RoleAssignment(
      `${name}-api-storage-blob-contributor`,
      {
        scope: args.storageAccountId,
        principalId: args.apiPrincipalId,
        principalType: authorization.PrincipalType.ServicePrincipal,
        roleDefinitionId: pulumi.interpolate`/subscriptions/${clientConfig.subscriptionId}/providers/Microsoft.Authorization/roleDefinitions/${ROLE_STORAGE_BLOB_DATA_CONTRIBUTOR}`,
      },
      childOpts
    );

    if (args.acrId) {
      new authorization.RoleAssignment(
        `${name}-api-acr-pull`,
        {
          scope: args.acrId,
          principalId: args.apiPrincipalId,
          principalType: authorization.PrincipalType.ServicePrincipal,
          roleDefinitionId: pulumi.interpolate`/subscriptions/${clientConfig.subscriptionId}/providers/Microsoft.Authorization/roleDefinitions/${ROLE_ACR_PULL}`,
        },
        childOpts
      );
    }

    if (args.azureOpenAiResourceId) {
      new authorization.RoleAssignment(
        `${name}-api-openai-user`,
        {
          scope: args.azureOpenAiResourceId,
          principalId: args.apiPrincipalId,
          principalType: authorization.PrincipalType.ServicePrincipal,
          roleDefinitionId: pulumi.interpolate`/subscriptions/${clientConfig.subscriptionId}/providers/Microsoft.Authorization/roleDefinitions/${ROLE_COGNITIVE_SERVICES_OPENAI_USER}`,
        },
        childOpts
      );
    }

    // 5. CanNotDelete Management Locks on stateful resources in production
    const locks: pulumi.Output<string>[] = [];
    if (args.enableDeletionLocks) {
      const sqlLock = new authorization.ManagementLockByScope(
        `${name}-lock-sql`,
        {
          lockName: "langlab-prod-cannot-delete-sql",
          scope: args.sqlServerId,
          level: authorization.LockLevel.CanNotDelete,
          notes: "Protects LangLab production SQL Server and databases from accidental deletion (#91).",
        },
        childOpts
      );
      const storageLock = new authorization.ManagementLockByScope(
        `${name}-lock-storage`,
        {
          lockName: "langlab-prod-cannot-delete-storage",
          scope: args.storageAccountId,
          level: authorization.LockLevel.CanNotDelete,
          notes: "Protects LangLab production media and export storage from accidental deletion (#91).",
        },
        childOpts
      );
      const kvLock = new authorization.ManagementLockByScope(
        `${name}-lock-kv`,
        {
          lockName: "langlab-prod-cannot-delete-kv",
          scope: args.keyVaultId,
          level: authorization.LockLevel.CanNotDelete,
          notes: "Protects LangLab production Key Vault secrets from accidental deletion (#91).",
        },
        childOpts
      );
      locks.push(sqlLock.id, storageLock.id, kvLock.id);
    }

    this.lockIds = pulumi.all(locks);
    this.registerOutputs({ lockIds: this.lockIds });
  }
}
