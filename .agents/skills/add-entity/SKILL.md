---
name: add-entity
description: "Adds a .NET domain entity or aggregate with invariants, domain errors, EF Core mapping and persistence verification. Додає сутність або агрегат."
---

# Add a domain entity

Establish who owns the data, how identity survives updates and which changes must be atomic. Consider whether a value object or a read projection already meets the need. Locate the owning domain and persistence context. Check where the same rule is enforced today.

1. Model creation and valid transitions. Protect invariants on every write path. Choose identity, equality, timestamps and concurrency handling deliberately. Keep provider-specific mapping outside domain logic.
2. Define stable errors for expected failures. Handle their HTTP representation at the delivery boundary. Raise a domain event when a meaningful fact has a consumer. Define a separate contract and delivery guarantees for effects crossing a boundary.
3. Configure the entity in the actual EF Core model. Verify the key, required fields, lengths, precision, relationships, delete behavior, indexes, conversions and any tenant or soft-delete filters. Check where the context applies configurations and how callers access it.
4. When schema changes are required, use [add-migration](../add-migration/SKILL.md). Check existing rows and repeated writes. Exercise valid and rejected transitions, reload persisted values and verify concurrency behavior where applicable.
5. If the task also requires a public use case, follow [add-feature](../add-feature/SKILL.md).
