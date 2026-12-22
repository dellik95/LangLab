# Local CI

From the repository root, use PowerShell 7.4+, .NET 11, Node.js 24 with npm, and Docker running Linux containers. Run trusted code only. Testcontainers and the stack checks talk to your Docker daemon. No runner registration, GitHub token, cloud login, Pulumi state or desktop deployment is required.

```powershell
pwsh -File infrastructure/ci/run.ps1
pwsh -File infrastructure/ci/run.ps1 -Job stack
```

| Job | Checks |
| --- | --- |
| `infrastructure` | Compile both Azure and Docker Pulumi projects with warnings treated as errors |
| `backend` | Release build, unit, contract, architecture and integration tests using disposable Testcontainers. Excludes real external providers. TRX files go to each project's TestResults folder. |
| `frontend` | Install dependencies from lockfiles, check translations and boundaries, compile both TypeScript projects, build the production bundle, run Vitest and mocked Playwright scenarios |
| `stack` | Build and run the actual API + SPA, migrator and importer images. Start isolated SQL Server, Redis and Mailpit containers. Apply migrations twice, import the catalog and run the authenticated browser suite with mock AI and billing disabled. |
| `all` | All the above, in order. The first failing command fails the run. |

The browser suites use Chromium. Install its OS dependencies once on Linux with `npx playwright install --with-deps chromium` from `tests/e2e` after `npm ci`. The GitHub runner does this automatically. The local suite performs clean npm installs, so stop any development server using the same node_modules first.

Each stack run creates its own Docker network and anonymous storage. Only the API and Mailpit UI expose random loopback ports. Cleanup runs on success or failure. No desktop volumes are mounted.

[GitHub CI](../../.github/workflows/ci.yml) runs the same script via `workflow_dispatch` only. GitHub requires that trigger on the default branch before it offers **Actions → CI → Run workflow**. Choose the revision and job there or use `gh workflow run ci.yml --ref develop -f job=all` after promotion to the default branch. The separate accessibility audit and Azure deployment remain manual.
