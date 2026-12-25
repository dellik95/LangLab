using LangLab.Ai.Infrastructure.Options;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;

namespace LangLab.Ai.Infrastructure.Health;

public sealed class AiDependencyHealthProbe(AiProviderRegistration ai) : IModuleDependencyHealthProbe
{
    public const string ChatName = "AI chat";

    public Task<IReadOnlyList<ModuleDependencyHealth>> ProbeAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ModuleDependencyHealth result = ai.ChatConfigured
            ? new(ChatName, HealthStatusValues.Configured, 0, "Configuration present, no live request")
            : ai.MockSelected
                ? new(ChatName, HealthStatusValues.Disabled, 0, "Integration disabled")
                : new(ChatName, HealthStatusValues.Unconfigured, 0, "Configuration incomplete");
        return Task.FromResult<IReadOnlyList<ModuleDependencyHealth>>([result]);
    }
}
