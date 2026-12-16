# LangLab Claude Instructions

See [AGENTS.md](AGENTS.md) for repository-wide agent rules, including:

- **Git & GitHub Identity:** `Oleksandr Lutskov <dellik95@gmail.com>` / `dellik95` only.
- **Branch Merge Policy (`deleteBranchOnMerge: false`):**
  - Always merge short-lived `feature`/`fix`/`chore`/`docs` PRs with `gh pr merge --delete-branch`.
  - NEVER use `--delete-branch` when merging between `develop` and `main`.
  - Never delete `main` or `develop`.
- **Engineering Standards:** [CONTRIBUTING.md](CONTRIBUTING.md) and [src/frontend/langlab-web/.gemini/GEMINI.md](src/frontend/langlab-web/.gemini/GEMINI.md).
