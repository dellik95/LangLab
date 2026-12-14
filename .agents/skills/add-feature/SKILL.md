---
name: add-feature
description: "Implements a .NET use case from command or query through its API and tests. Створює вертикальний зріз функціональності бекенду LangLab."
---

# Implement a use case

Identify the actor, permission, inputs, state transitions and observable outcomes. Inspect an adjacent feature and its registration. Decide which parts serve this use case. Keep work within the requested scope.

1. For a state change, define the command and expected failures. For a read, specify the projection, ownership filter, ordering and limits. Use the [command](references/command-slice.md) or [query](references/query-slice.md) example for the relevant shape.
2. Separate input checks from invariants that must hold at every entry point. Put the latter with their owner. For new domain behavior see [add-entity](../add-entity/SKILL.md). Check how validation actually runs in the host.
3. Implement the handler. Derive identity from the trusted caller context, scope access to the intended resource, pass cancellation through I/O, and use the owning module’s result and error contract. For writes identify commit, concurrency, retries, side effects and cache invalidation when relevant. For reads expose only the required fields.
4. If exposed over HTTP, verify routing, authorization, error mapping, success codes and OpenAPI. Check both handler registration and route mapping. See the [endpoint example](references/endpoint.md).
5. Confirm the use case through its actual entry point. Cover the important success, failure and ownership paths using the [test workflow](../add-tests/SKILL.md) and [examples](references/tests.md). Check any affected contract and build the owning project.

The four references use a sample Todos application. Treat its interfaces, packages, paths and discovery mechanisms as examples. Resolve equivalents in the target application before generating code.
