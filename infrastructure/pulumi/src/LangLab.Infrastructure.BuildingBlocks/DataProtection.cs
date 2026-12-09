using Pulumi;
using Sql = Pulumi.AzureNative.Sql;
using Storage = Pulumi.AzureNative.Storage;
using Authorization = Pulumi.AzureNative.Authorization;

namespace LangLab.Infrastructure.BuildingBlocks;

public sealed class DataProtectionArgs
{
    public required string Environment { get; init; }
    public required Input<string> ResourceGroupName { get; init; }
    public required Input<string> SqlServerName { get; init; }
    public required Input<string> SqlDatabaseName { get; init; }
    public required Input<string> SqlServerId { get; init; }
    public required int SqlBackupRetentionDays { get; init; }
    public required Input<string> StorageAccountName { get; init; }
    public required Input<string> StorageAccountId { get; init; }
    public required int BlobRetentionDays { get; init; }
    public required Input<string> KeyVaultId { get; init; }
    public required Input<string> ApiPrincipalId { get; init; }
    public Input<string>? AcrId { get; init; }
    public Input<string>? AzureOpenAiResourceId { get; init; }
    public required bool EnableDeletionLocks { get; init; }
}
public sealed class LangLabDataProtection : ComponentResource
{
    private const string ROLE_KEY_VAULT_SECRETS_USER = "4633458b-17de-408a-b874-0445c86b69e6";
    private const string ROLE_STORAGE_BLOB_DATA_CONTRIBUTOR = "ba92f5b4-2d11-453d-a403-e96b0029c9fe";
    private const string ROLE_ACR_PULL = "7f951dda-4ed3-4680-a7ca-43fe172d538d";
    private const string ROLE_COGNITIVE_SERVICES_OPENAI_USER = "5e0bd9bd-7b93-4f28-af87-19fc36ad61bd";
    public Authorization.RoleAssignment KvSecretsUserRole { get; }
    public Output<string[]> LockIds { get; }
    public LangLabDataProtection(string name, DataProtectionArgs args) : base("langlab:infra:DataProtection", name)
    {
        var clientConfig = Authorization.GetClientConfig.Invoke();
        var childOpts = new CustomResourceOptions { Parent = this };
        new Sql.BackupShortTermRetentionPolicy($"{name}-sql-pitr", new Sql.BackupShortTermRetentionPolicyArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            ServerName = args.SqlServerName,
            DatabaseName = args.SqlDatabaseName,
            PolicyName = "default",
            RetentionDays = args.SqlBackupRetentionDays,
            DiffBackupIntervalInHours = 12,
        }, childOpts);
        if (args.Environment == "prod")
        {
            new Sql.LongTermRetentionPolicy($"{name}-sql-ltr", new Sql.LongTermRetentionPolicyArgs
            {
                ResourceGroupName = args.ResourceGroupName,
                ServerName = args.SqlServerName,
                DatabaseName = args.SqlDatabaseName,
                PolicyName = "default",
                WeeklyRetention = "P4W",
                MonthlyRetention = "P3M",
                YearlyRetention = "PT0S",
                WeekOfYear = 1,
            }, childOpts);
        }
        new Storage.BlobServiceProperties($"{name}-blob-protection", new Storage.BlobServicePropertiesArgs
        {
            ResourceGroupName = args.ResourceGroupName,
            AccountName = args.StorageAccountName,
            BlobServicesName = "default",
            IsVersioningEnabled = args.Environment == "prod",
            DeleteRetentionPolicy = new Storage.Inputs.DeleteRetentionPolicyArgs
            {
                Enabled = true,
                Days = args.BlobRetentionDays,
            },
            ContainerDeleteRetentionPolicy = new Storage.Inputs.DeleteRetentionPolicyArgs
            {
                Enabled = true,
                Days = args.BlobRetentionDays,
            },
        }, childOpts);
        this.KvSecretsUserRole = new Authorization.RoleAssignment($"{name}-api-kv-secrets-user", new Authorization.RoleAssignmentArgs
        {
            Scope = args.KeyVaultId,
            PrincipalId = args.ApiPrincipalId,
            PrincipalType = Authorization.PrincipalType.ServicePrincipal,
            RoleDefinitionId = Output.Format($"/subscriptions/{clientConfig.Apply(c => c.SubscriptionId)}/providers/Microsoft.Authorization/roleDefinitions/{ROLE_KEY_VAULT_SECRETS_USER}"),
        }, childOpts);
        new Authorization.RoleAssignment($"{name}-api-storage-blob-contributor", new Authorization.RoleAssignmentArgs
        {
            Scope = args.StorageAccountId,
            PrincipalId = args.ApiPrincipalId,
            PrincipalType = Authorization.PrincipalType.ServicePrincipal,
            RoleDefinitionId = Output.Format($"/subscriptions/{clientConfig.Apply(c => c.SubscriptionId)}/providers/Microsoft.Authorization/roleDefinitions/{ROLE_STORAGE_BLOB_DATA_CONTRIBUTOR}"),
        }, childOpts);
        if (args.AcrId is not null)
        {
            new Authorization.RoleAssignment($"{name}-api-acr-pull", new Authorization.RoleAssignmentArgs
            {
                Scope = args.AcrId,
                PrincipalId = args.ApiPrincipalId,
                PrincipalType = Authorization.PrincipalType.ServicePrincipal,
                RoleDefinitionId = Output.Format($"/subscriptions/{clientConfig.Apply(c => c.SubscriptionId)}/providers/Microsoft.Authorization/roleDefinitions/{ROLE_ACR_PULL}"),
            }, childOpts);
        }
        if (args.AzureOpenAiResourceId is not null)
        {
            new Authorization.RoleAssignment($"{name}-api-openai-user", new Authorization.RoleAssignmentArgs
            {
                Scope = args.AzureOpenAiResourceId,
                PrincipalId = args.ApiPrincipalId,
                PrincipalType = Authorization.PrincipalType.ServicePrincipal,
                RoleDefinitionId = Output.Format($"/subscriptions/{clientConfig.Apply(c => c.SubscriptionId)}/providers/Microsoft.Authorization/roleDefinitions/{ROLE_COGNITIVE_SERVICES_OPENAI_USER}"),
            }, childOpts);
        }
        var locks = new List<Output<string>>();
        if (args.EnableDeletionLocks)
        {
            var sqlLock = new Authorization.ManagementLockByScope($"{name}-lock-sql", new Authorization.ManagementLockByScopeArgs
            {
                LockName = "langlab-prod-cannot-delete-sql",
                Scope = args.SqlServerId,
                Level = Authorization.LockLevel.CanNotDelete,
                Notes = "Protects LangLab production SQL Server and databases from accidental deletion (#91).",
            }, childOpts);
            var storageLock = new Authorization.ManagementLockByScope($"{name}-lock-storage", new Authorization.ManagementLockByScopeArgs
            {
                LockName = "langlab-prod-cannot-delete-storage",
                Scope = args.StorageAccountId,
                Level = Authorization.LockLevel.CanNotDelete,
                Notes = "Protects LangLab production media and export storage from accidental deletion (#91).",
            }, childOpts);
            var kvLock = new Authorization.ManagementLockByScope($"{name}-lock-kv", new Authorization.ManagementLockByScopeArgs
            {
                LockName = "langlab-prod-cannot-delete-kv",
                Scope = args.KeyVaultId,
                Level = Authorization.LockLevel.CanNotDelete,
                Notes = "Protects LangLab production Key Vault secrets from accidental deletion (#91).",
            }, childOpts);
            locks.Add(sqlLock.Id);
            locks.Add(storageLock.Id);
            locks.Add(kvLock.Id);
        }
        LockIds = Output.All(locks.ToArray()).Apply(ids => ids.ToArray());
        RegisterOutputs(new Dictionary<string, object?> { { "lockIds", LockIds } });
    }
}
