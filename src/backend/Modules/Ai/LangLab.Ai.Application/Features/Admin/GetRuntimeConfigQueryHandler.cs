using LangLab.Ai.Application.Common.Abstractions;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class GetRuntimeConfigQueryHandler(
    IAiRuntimeCatalog catalog,
    IAdminAiRepository repository)
{
    public async Task<AdminAiRuntimeDto> HandleAsync(CancellationToken cancellationToken = default)
    {
        var runtime = await catalog.GetRuntimeAsync(cancellationToken);
        var versions = await repository.GetAllAgentVersionsAsync(cancellationToken);

        var merged = new Dictionary<(string Provider, string Model), AdminAiModelOptionDto>(
            new ProviderModelComparer());

        foreach (var item in runtime.Models)
        {
            merged[(item.Provider, item.Model)] = item;
        }

        foreach (var version in versions)
        {
            if (string.IsNullOrWhiteSpace(version.Provider) || string.IsNullOrWhiteSpace(version.Model))
            {
                continue;
            }

            var key = (version.Provider.Trim(), version.Model.Trim());
            if (!merged.ContainsKey(key))
            {
                merged[key] = new AdminAiModelOptionDto(
                    Provider: key.Item1,
                    Model: key.Item2,
                    Label: key.Item2,
                    InputPricePer1kTokensUsd: version.InputPricePer1kTokensUsd,
                    OutputPricePer1kTokensUsd: version.OutputPricePer1kTokensUsd,
                    IsInstalledLocally: false,
                    IsConfiguredDefault: false,
                    IsRecommended: false);
            }
        }

        var ordered = merged.Values
            .OrderByDescending(m => string.Equals(m.Provider, runtime.ActiveProvider, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(m => m.IsConfiguredDefault)
            .ThenByDescending(m => m.IsInstalledLocally)
            .ThenByDescending(m => m.IsRecommended)
            .ThenBy(m => m.Provider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Model, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return runtime with { Models = ordered };
    }

    private sealed class ProviderModelComparer : IEqualityComparer<(string Provider, string Model)>
    {
        public bool Equals((string Provider, string Model) x, (string Provider, string Model) y) =>
            string.Equals(x.Provider, y.Provider, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Model, y.Model, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Provider, string Model) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Provider),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Model));
    }
}
