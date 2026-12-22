# LangLab Documentation

**Language / Мова:** [Українська](../README.md) | **English**

**LangLab** is a multilingual AI-powered language learning platform (MVP focus: Spanish `es`; UI locales: `uk` and `en`), built as a modular monolith on **.NET 11 (C# 15)** + **Angular 22.3 (Tailwind CSS v4, `@ngrx/signals`)**, deployed to Azure (`westeurope`) via **Pulumi**.

---

## Documentation Map

### 1. Core Technical Guides
- [Getting Started & Local Development](getting-started.md) — prerequisites, Pulumi for Docker (`SQL Server`, `Redis`, `Mailpit`, `Piper TTS`), `.env`, `LangLab.Migrator`, `ContentImporter`, running API + SPA, test commands & troubleshooting.
- [System Architecture Overview](architecture.md) — system context, 4 isolated domain modules, Clean Architecture layers & `NetArchTest` rules.
- [Backend Technical Reference (.NET 11)](backend.md) — 28-project structure, `BuildingBlocks`, 4 `DbContext`s & SQL schemas, middleware/filters pipeline, complete 36-group API endpoint map, `AgentRunner` AI gateway, 2-tier TTS cache, background workers & CLI tools.
- [Frontend Technical Reference (Angular 22.3)](frontend.md) — 3 shells with per-route lazy loading (75 chunks), HTTP interceptor chain & 401 silent refresh sequence, `extractApiError`, Signals stores, Day/Night design system, PWA & automatic offline cache (`IndexedDB`).
- [Platform Feature Map & Live Screenshots](features-overview.md) — end-to-end learner journey, courses with multiple programs per level, interactive handbook lessons, 13 practice modes, FSRS-5 vocabulary, 8 AI Studio agents + RAG, Admin Console, and real UI screenshots.
- [Security, Authentication, RBAC, Entitlements & GDPR](security-and-auth.md) — Access JWT + Refresh Family Rotation, `CredentialsVersion`, MFA (TOTP), Google OIDC, perimeter guards, RBAC/Entitlements matrices & GDPR export/deletion.
- [CI/CD, Azure Infrastructure (Pulumi) & Operations](operations-and-ci-cd.md) — GitHub Actions (`ci.yml`, `cd.yml`, `a11y.yml`), multi-stage Docker monolith, Azure FinOps free-first topology, OpenTelemetry, Health Checks & operational runbooks.
- [Developer Guide, Standards & Testing Matrix](development-guide.md) — Git-flow (`feat/*` → `develop` → `main`), .NET 11 & Angular 22 coding conventions, adding EF Core migrations, and full test matrix.

### 2. Architecture Conventions
- [ADR-004 · Multi-Language Conventions (R1–R8)](../architecture/multi-language-conventions.md) — `targetLanguage` / `uiLocale` / `instructionLocale` axes, language registry, text normalization & parameterized AI prompts.

### 3. Real Application Screenshots (`../screenshots/`)
All screenshots in [`docs/screenshots/`](../screenshots/) are captured directly from the live LangLab app (`1440×900`):
- **Public Portal:** [`landing-light.png`](../screenshots/landing-light.png), [`landing-dark.png`](../screenshots/landing-dark.png), [`login-light.png`](../screenshots/login-light.png)
- **Student Cabinet:** [`dashboard-light.png`](../screenshots/dashboard-light.png), [`catalog-light.png`](../screenshots/catalog-light.png), [`course-detail-light.png`](../screenshots/course-detail-light.png), [`lesson-player-light.png`](../screenshots/lesson-player-light.png), [`practice-center-light.png`](../screenshots/practice-center-light.png), [`ai-tutor-light.png`](../screenshots/ai-tutor-light.png)
- **Admin Console:** [`admin-overview-light.png`](../screenshots/admin-overview-light.png), [`admin-courses-light.png`](../screenshots/admin-courses-light.png)
