using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

public sealed class MockPlaygroundSimulator : IAiPlaygroundSimulator
{
    public IAiChatProvider Provider { get; } = new MockLlmProvider();
}
