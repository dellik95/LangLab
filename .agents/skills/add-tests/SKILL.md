---
name: add-tests
description: "Backfills .NET handler, validation and HTTP integration coverage for an existing Clean Architecture use case. Доповнює тести сценарію LangLab."
---

# Test an existing use case

Trace the request through validation, the handler and the endpoint. Map existing tests to each observable outcome. Pick the narrowest test for each uncovered behavior and use the owning test project’s installed fixtures and assertion libraries.

- Handler tests should prove the successful state change, expected failures and any required events. Re-read persisted state independently. Verify a rejected request leaves no unintended side effect.
- For validation, cover relevant limits, omitted fields and one valid input through the actual validation mechanism. Exercise time-sensitive rules with controlled time.
- For HTTP contracts, exercise the application host. Check status and body, caller permissions, ownership isolation and error translation. Confirm a successful write through a follow-up read where meaningful.
- Cover provider-specific constraints, concurrency and transaction behavior using a representative database. Make setup independent of execution order and avoid real external services.

See [sample tests](../add-feature/references/tests.md) for the supplied template’s xUnit patterns. Select existing fixtures in the target solution. Run the affected tests with an explicit project path. Confirm discovery and report failures, skipped integration dependencies and the tested behavior.
