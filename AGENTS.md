# LangLab Agent Instructions

## Git & GitHub Identity

- Use only the pet-project Git identity: `Oleksandr Lutskov <dellik95@gmail.com>` and GitHub account `dellik95`.
- Never use employer-domain email addresses or work accounts in commits, `git config`, PRs, or documentation examples.
- For test fixtures or examples requiring an email address, use a generic placeholder such as `test@example.com`.

## Branching & Pull Request Merge Policy

- Long-lived branches: `main` (default/release) and `develop` (integration). Never delete `main` or `develop`.
- Repository setting `deleteBranchOnMerge` MUST remain `false` so `develop` and `main` can never be deleted automatically on merge.
- Always merge `feature/*`, `feat/*`, `fix/*`, `chore/*`, `docs/*`, `codex/*`, and other short-lived topic PRs with:
  ```bash
  gh pr merge <pr-number> --delete-branch
  ```
- NEVER pass `--delete-branch` when merging between `develop` and `main` (e.g., `develop` -> `main` release PRs or `main` -> `develop` back-merges).

## Engineering Standards

- Follow [CONTRIBUTING.md](CONTRIBUTING.md) for backend (.NET 11 / C# 15), EF Core migrations, and Definition of Done.
- Follow [src/frontend/langlab-web/.gemini/GEMINI.md](src/frontend/langlab-web/.gemini/GEMINI.md) for Angular 22.3 frontend standards.
- Follow [docs/architecture/multi-language-conventions.md](docs/architecture/multi-language-conventions.md) for multi-language rules (R1–R8).
