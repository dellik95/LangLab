---
name: dotnet-ai-evaluation
description: Test .NET AI quality, safety, content filtering, telemetry and regressions with Microsoft.Extensions.AI.Evaluation.
---

# AI evaluation and safety

Start in src/backend/Modules/Ai. Read [LangLab guidance](../../../docs/dotnet-ai.md) and verify installed APIs before editing.

1. Build a versioned, anonymized set covering Ukrainian and Spanish prompts, ambiguous requests, refusals, injection, leaked personal data and missing sources. Record expected facts and prohibited outcomes.
2. Run deterministic tests first for schema, authorization, citation IDs, cancellation and quota accounting. Fail on any cross-user disclosure.
3. Use Microsoft.Extensions.AI.Evaluation evaluators for relevance and groundedness with matching context. Verify evaluator-specific prerequisites for safety metrics. Review disputed samples manually and record judge deployment and rubric.
4. Compare baseline and candidate on identical inputs. Separate results by language and scenario. Invalidate cached responses when prompt, model, tools or corpus change. Run fresh calls for latency and variability.
5. Use evaluation reporting with restricted storage. Capture duration, token usage, failure category and model version via OpenTelemetry without prompt bodies. Inspect exported traces for sensitive fields.
6. Report sample counts, failures, p95 latency and cost per successful task. State which live checks were skipped. Block release on authorization regressions and compare quality against agreed thresholds.

Run the affected build and tests. Report evidence and any unverified provider behavior.

## Technical references

Read the relevant guide before implementing or reviewing that part of the task.

- [Оцінювання відповідей і звіти](references/quality.md)
- [Контентні фільтри й тести безпеки](references/safety.md)
