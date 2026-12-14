---
name: ca-review
description: "Reviews .NET changes or a feature for Clean Architecture, correctness, ownership and test gaps with file and line evidence. Аудит архітектури та змін бекенду."
---

# Review a Clean Architecture change

Review the scope supplied by the user. For pending changes include staged, unstaged and relevant untracked files. Trace the behavior through the actual entry point. For review-only requests report findings without editing.

- Identify the business outcome, owner and assumptions. Check whether current layers, module boundaries and dependency assertions protect that outcome. Compare an alternative if they introduce coupling, duplicate decisions or hide data ownership. A difference from the template alone is insufficient evidence of a defect.
- Follow project references, exposed types, dependency registration and data access. Check whether delivery and persistence details can change independently of domain policy. Look for leaked provider types, pass-through layers and unintended cross-module writes.
- Verify request validation, business invariants, authentication, permissions, ownership filters, expected error handling and HTTP mappings. Check timestamps, cancellation and observability when relevant.
- For writes, examine concurrency, commit order, retry behavior, events, outbox delivery and cache scope and invalidation. For reads, check projection, bounds and data isolation.
- Match the important outcomes to tests. Run relevant builds and tests where practical. Explain any unverified condition.

Order findings by impact. For each provide a file and line, a triggering scenario, the observed or likely consequence and a targeted fix. Identify convention preferences separately from regressions. If the review finds no actionable defects, state that and describe any remaining verification gaps.
