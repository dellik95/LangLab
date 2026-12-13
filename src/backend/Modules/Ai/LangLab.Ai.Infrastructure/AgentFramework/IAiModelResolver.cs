namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Single source of truth for resolving the effective AI chat deployment/model name
/// across client registration and per-request invocations.
/// </summary>
public interface IAiModelResolver
{
    string ResolveDefaultModel();
    string ResolveEffectiveModel(string? requestedModel);
}
