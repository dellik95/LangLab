---
name: test-authoring
description: "Writes or fixes tests, finds untested sources and repairs test project wiring, including .NET xUnit, NUnit and MSTest."
license: MIT
metadata:
  portability: portable
  binding: optional-overlay
  binding-revision: "1"
---

# Test Authoring

Router for writing, repairing, and wiring tests. Paths are relative to this
folder; open only the files your intent needs.

## Route by intent

| Intent | Read |
|---|---|
| Your own C#/.NET production change needs durable tests | [references/test-code-changes.md](references/test-code-changes.md) first. Add [references/web-and-ui-harnesses.md](references/web-and-ui-harnesses.md) only for ASP.NET Core, Blazor, gRPC, or proxy changes |
| Generate, repair, or strengthen tests for existing code | [references/code-testing.md](references/code-testing.md), [references/unit-test-generation.md](references/unit-test-generation.md), and the language file below |
| Fix, modernize, or explain MSTest tests or `MSTESTxxxx` | [references/writing-mstest-tests.md](references/writing-mstest-tests.md); retry, OS/CI conditions, parallelization, analyzer rules: [references/advanced-mstest-patterns.md](references/advanced-mstest-patterns.md) |
| Create or repair test project or solution wiring | [references/scaffold-dotnet-test-project.md](references/scaffold-dotnet-test-project.md) |
| Find source files without tests (static pairing) | [references/find-untested-sources.md](references/find-untested-sources.md) |

Language files: `references/lang-<name>.md` for `dotnet`, `python`,
`typescript` (also JavaScript), `go`, `java`, `kotlin`, `rust`, `ruby`,
`swift`, `powershell`, `cpp`. `references/lang-<name>-examples.md` exists for
every language except `swift`; read it only when there are no representative
local tests and the base file is insufficient.

## Workflow

1. Classify the intent. When a workflow file and a language file both apply,
   read them in one parallel batch.
2. For MSTest, test-project scaffolding, or own-change work, check the repository
   overlay as directed in the reference before discovery. Inspect local tests, framework,
   installed versions, and build entry point as needed; local conventions win
   over examples.
3. Keep C#/.NET own-change work focused even across several files unless the
   user asks for broad or comprehensive tests. Focused work skips the broad pipeline and
   its `<TESTAGENT_DIR>` state files.
4. Follow the selected reference's workflow. When authoring tests, iterate
   with the narrowest relevant command if execution is allowed, then follow
   the reference's final-run and handoff rules.

## Static pairing (non-negotiable)

Always run the matching analyzer from this skill folder (.NET-only repositories:
Roslyn; otherwise: Python). Pass the absolute path of the requested repository or
package root. For Python, add `--include-tested` when paired sources must also be
listed. Never substitute manual globbing; label the result a static heuristic,
not coverage.

```text
dotnet run scripts/Find-UntestedSources.cs -- <repo-root>
python scripts/find_untested_sources.py <repo-root>
```

## Invariants

- **Test-only boundary:** change tests and test-project wiring only. Never edit
  production code to add testability seams or to expose internals
  (`InternalsVisibleTo`). Exceptions apply only to
  own-change work (`references/test-code-changes.md`): the production change the
  user asked for, the one-line `public partial class Program { }` that
  `references/web-and-ui-harnesses.md` prescribes when no accessible type in
  the entry-point assembly can serve as the factory marker, and the exclusion
  that keeps a nested test project out of the production project. On a tests-only
  request, use an accessible existing type as the factory marker, or report the
  gap. Route explicit seam requests to `dotnet-testability`.
- **No pipeline recursion:** inside `test-engineer` or an implementer subagent,
  read the needed `references/*.md` directly; do not re-enter this skill or
  invoke `test-engineer` again.
- **Report-safe names, truthful validation:** give each case a stable,
  descriptive display name without interpolated raw input, control characters, or
  unpaired surrogates; fix the metadata, never the tested data. Report real build
  and test results; never present an unrun, failed, or zero-discovery run as
  passing. For C#/.NET own-change work, follow Step 8 of
  `references/test-code-changes.md`, including validation of configured report artifacts.
  For standalone suite design or when naming or validation rules are unclear, read the
  [report-safe section](references/unit-test-generation.md#report-safe-test-names-and-result-validation)
  of `unit-test-generation.md`; a focused change does not require the whole file.

## Not this skill

- Non-obvious test commands or filters, platform detection, coverage, or CRAP in .NET: `dotnet-test-runner`.
- Read-only smell, assertion, or gap review: `test-review`.
- Red-green proof, tagging, mutation verification: `test-evidence`.
- Seams such as `TimeProvider` or `IFileSystem` in production code: `dotnet-testability`.
