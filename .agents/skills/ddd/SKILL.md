---
name: ddd
description: Applies and critiques Domain-Driven Design (DDD) in .NET. Use for bounded contexts, ubiquitous language, aggregates, invariants, value objects, domain and integration events. Допомагає переглянути доменну модель та межі відповідальності.
---

# Domain-Driven Design

Build a candidate model from business decisions, terminology and failure scenarios before comparing it with existing modules, entity classes or tables. Record unverified business assumptions. A namespace or a passing architecture test establishes where code lives today.

## Strategic design

1. Pick a representative scenario and a counterexample. Identify the actor, command, relevant facts, policy, outcome and owner of each decision. Look for terms that mean different things to different people. Record the meaning and lifecycle within each candidate bounded context.
2. Map relationships between contexts. Who owns each fact, who translates it, who may change it and what delay or unavailability can callers tolerate? Distinguish core business rules from supporting workflows and simple record keeping.
3. Test the boundaries against business changes. Frequent coordination for a single invariant can indicate a misplaced split. Incompatible meanings, independent policies and conflicting lifecycles can justify separation. Compare moving a rule, changing a contract, merging or separating responsibilities. Choose deployment boundaries independently.

## Tactical design

- State each invariant in a form a business expert can check. Identify what must be true at commit, what can converge later, and which failure or concurrent command could violate it. Derive the smallest useful consistency boundary from those requirements.
- Put mutations that protect the invariant behind its owner. Choose entities for continuity of identity and value objects for values with meaningful equality or validation. Use a domain service for a decision spanning concepts, and application orchestration for I/O and coordination. Use the simplest model that carries the rule.
- Distinguish a fact raised within a context from a versioned message sent to another owner. Specify transaction timing and failure handling. When durable delivery matters, consider an outbox and idempotent consumer. Check duplicates, out-of-order messages and replay after partial failure. Choose repositories, direct persistence access and read projections by the boundary they protect.
- Verify with concrete examples of a valid transition, a rejected transition and a retry or race when applicable. Assert business outcomes, including the absence of duplicate effects.

For example, distinguish a payment reported by a provider from a learner’s right to access material. Identify the authority for each fact. Walk through a duplicate payment notification and a late cancellation. Decide what must be atomic, how stale access is handled and what a retry can safely repeat.

For reviews, report evidence for and against the current boundaries, the proposed ownership, alternatives and migration impact. For implementation, preserve externally consumed contracts or provide an explicit transition path.

Use the [community C# examples](references/ddd.md) for tactical patterns. Treat the interceptor and storage choices as illustrations. Check handler failures, retries and event dispatch timing before adopting them. For strategic analysis see [Microsoft’s domain analysis guide](https://learn.microsoft.com/en-us/azure/architecture/microservices/model/domain-analysis).
