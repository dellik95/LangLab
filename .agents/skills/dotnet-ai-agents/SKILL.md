---
name: dotnet-ai-agents
description: Implement Microsoft Agent Framework workflows, AIFunction tool calling and MCP clients or servers with bounded execution.
---

# Agents and MCP tools

Start in src/backend/Modules/Ai. Read [LangLab guidance](../../../docs/dotnet-ai.md) and verify installed APIs before editing.

1. Inspect AgentWorkflowCoordinator and AgentRunner. Use explicit workflow steps for fixed sequences. Delegate tool choice to an agent only where the path depends on observations.
2. Define narrow functions via AIFunctionFactory.Create. Bind identity and services from authenticated request scope. Validate model arguments and authorize each operation inside the tool.
3. Choose one invocation loop, Agent Framework or UseFunctionInvocation. Cap turns, elapsed time and tool output. Return sanitized validation hints and stop repeated invalid calls.
4. For MCP, restrict servers and tools to an allowlist. Inspect schemas before exposing them. Treat descriptions and results as untrusted. Keep credentials server-side. Check transport, manifest and package identity before any authorized publication.
5. Require confirmation bound to exact side effects. Persist an idempotency key before retryable writes and reconcile ambiguous outcomes. Parallelize independent reads only.
6. Simulate a forged user ID, duplicate invocation, timeout after a write and looping tool calls. Verify denied actions produce no writes and resumed workflows do not duplicate them.

Run the affected build and tests. Report evidence and any unverified provider behavior.

## Technical references

Read the relevant guide before implementing or reviewing that part of the task.

- [Виклик функцій і перевірка аргументів](references/function-calling.md)
- [Протокол MCP, клієнт і сервер](references/mcp.md)
- [Агенти й керовані робочі процеси](references/workflow.md)
