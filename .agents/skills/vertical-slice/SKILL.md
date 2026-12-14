---
name: vertical-slice
description: Designs and audits Vertical Slice Architecture (VSA) in .NET. Use for feature boundaries, end-to-end use cases, coupling, CQRS and restructuring changes that span layers. Перевіряє вертикальні зрізи та межі функцій.
---

# Vertical Slice Architecture

Start from an observable user or system action. Describe its inputs, permissions, outcome and failure paths before looking at folders. Treat the current project layout and its architecture tests as evidence of earlier choices. Establish which constraints are still justified.

## Evaluate the slice

1. Trace one representative change from caller through transport, validation, business decisions, persistence and side effects to the response and tests. Include UI state, retries and background consumers when affected. Map the files and owners that must change together. Use related commits to check which changes actually co-occur when available.
2. Compare with a neighboring operation on the same resource. Identify accidental coupling such as a shared request with unrelated optional fields, a handler calling another handler, or a feature reaching into another owner’s storage. Identify shared policy that must stay consistent across entry points.
3. Draw a candidate boundary around the behavior that changes together. Give each operation a clear entry point. Keep local mapping, queries and validation near their consumers. Place a genuinely shared invariant with its owner. Distinguish an independent read projection from a write that must protect consistency.
4. Compare the candidate with the current design and a simpler option. Consider how many unrelated callers must change, transaction scope, data ownership, duplicated rules, test isolation and operational cost. Justify choices about assemblies, mediator pipelines, HTTP result types and persistence independently. A folder move alone provides little evidence of lower coupling.
5. For implementation, migrate a coherent operation at a time. Preserve public behavior, authorization, error mapping and cancellation unless the task changes them. Test the entry point, one important failure and the neighboring feature most likely to regress.

For example, changing a catalogue card should have a different impact from changing who can start a paid lesson. Trace where each decision belongs and which contract they genuinely share. Consider a separate read projection if a display change forces changes to purchase rules.

For an audit, cite the affected path and explain the consequence of a concrete future change. State what to keep, split or combine and which observation would change the recommendation. Only change code when implementation is in scope.

Use the [community C# example](references/vertical-slice.md) for a concrete slice and alternative handler styles. Its single-project layout, endpoint discovery and data access are implementation choices. [Jimmy Bogard’s original explanation](https://www.jimmybogard.com/vertical-slice-architecture/) describes the axis of change.
