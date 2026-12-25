using Microsoft.Extensions.Options;

namespace LangLab.Knowledge.Infrastructure.Options;

internal sealed class ValidateKnowledgeVectorStoreOptions : IValidateOptions<KnowledgeVectorStoreOptions>
{
    public ValidateOptionsResult Validate(string? name, KnowledgeVectorStoreOptions options)
    {
        var errors = new ValidateOptionsResultBuilder();
        if (options.SyncInterval.TotalMilliseconds is < 1 or > uint.MaxValue - 1)
            errors.AddError("Knowledge:SyncInterval must be a positive interval supported by PeriodicTimer.");
        if (string.IsNullOrWhiteSpace(options.CollectionName))
            errors.AddError("Knowledge:CollectionName is required.");

        // Auto has already been resolved by PostConfigure.
        if (string.Equals(options.Provider, "CosmosNoSql", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(options.CosmosEndpoint, UriKind.Absolute, out _))
                errors.AddError("Knowledge:CosmosEndpoint must be an absolute URI for CosmosNoSql.");
            if (string.IsNullOrWhiteSpace(options.DatabaseName))
                errors.AddError("Knowledge:DatabaseName is required for CosmosNoSql.");
        }
        else if (!string.Equals(options.Provider, "None", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(options.Provider, "InMemory", StringComparison.OrdinalIgnoreCase))
        {
            errors.AddError("Knowledge:Provider must select Auto, InMemory, CosmosNoSql or None.");
        }

        return errors.Build();
    }
}
