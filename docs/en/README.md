# LangLab Documentation

**Language / Мова:** [Українська](../README.md) | **English**

**LangLab** is a multilingual AI-powered language learning platform (MVP focus: Spanish `es`; UI locales: `uk` and `en`), built as a modular monolith on **.NET 11 (C# 15)** + **Angular 22.3 (Tailwind CSS v4, `@ngrx/signals`)**, deployed to Azure (`westeurope`) via **Pulumi**.

---

## Documentation Map

### 1. Core Technical Guides (Start Here)
- [Getting Started & Local Development](getting-started.md) — prerequisites, Docker Compose (`SQL Server`, `Redis`, `Mailpit`, `Piper TTS`), `.env`, `LangLab.Migrator`, `ContentImporter`, running API + SPA, test commands & troubleshooting.
- [System Architecture Overview](architecture.md) — system context, 4 isolated domain modules, Clean Architecture layers & `NetArchTest` rules.
- [Backend Technical Reference (.NET 11)](backend.md) — 28-project structure, `BuildingBlocks`, 4 `DbContext`s & SQL schemas, middleware/filters pipeline, complete 36-group API endpoint map, `AgentRunner` AI gateway, 2-tier TTS cache, background workers & CLI tools.
- [Frontend Technical Reference (Angular 22.3)](frontend.md) — 3 shells with per-route lazy loading (75 chunks), HTTP interceptor chain & 401 silent refresh sequence, `extractApiError`, Signals stores, Day/Night design system, PWA & automatic offline cache (`IndexedDB`).
- [Platform Feature Map](features-overview.md) — end-to-end learner journey, courses with multiple programs per level, interactive handbook lessons, 13 practice modes, FSRS-5 vocabulary, 8 AI Studio agents + RAG, billing, offline mode, and Admin Console.
- [Security, Authentication, RBAC, Entitlements & GDPR](security-and-auth.md) — Access JWT + Refresh Family Rotation, `CredentialsVersion`, MFA (TOTP), Google OIDC, perimeter guards (CSRF, Rate Limiting, Path Traversal, SSML, Stripe Replay, Open Redirect), RBAC/Entitlements matrices & GDPR export/deletion.
- [CI/CD, Azure Infrastructure (Pulumi) & Operations](operations-and-ci-cd.md) — GitHub Actions (`ci.yml`, `cd.yml`, `a11y.yml`), multi-stage Docker monolith, Azure FinOps free-first topology, OpenTelemetry, Health Checks & operational runbooks.
- [Developer Guide, Standards & Testing Matrix](development-guide.md) — Git-flow (`feat/*` → `develop` → `main`), .NET 11 & Angular 22 coding conventions, adding EF Core migrations, and full test matrix.

---

### 2. Architecture Decision Records (ADRs) & Data Models (`../architecture/`)
- [ADR-001 · Tech Stack](../architecture/adr-001-tech-stack.md)
- [ADR-002 · Modular Monolith & Module Boundaries](../architecture/adr-002-modular-monolith.md)
- [ADR-003 · Inter-Module Communication & SignalR](../architecture/adr-003-inter-module-communication.md)
- [ADR-004 · Multi-Language Conventions (R1–R8)](../architecture/multi-language-conventions.md)
- [ADR-005 · Caching (`HybridCache`) & Interceptors](../architecture/adr-005-caching-and-interceptors.md)
- [Domain & Relational Data Models (ER Diagram & Tables)](../architecture/domain-models.md)

---

### 3. Design System (`../design/`)
- [Design System & Visual Tokens](../design/design-system.md)
- [Mobile App Design](../design/mobile-app-design.md)

---

### 4. Detailed Feature Specifications (Ukrainian originals in `../features/`)
- **Public:** [Landing & Demo](../features/public/landing-and-demo.md) · [Pricing & Subscriptions](../features/public/pricing-and-subscriptions.md)
- **Auth & Account:** [Login](../features/auth/login.md) · [Registration](../features/auth/registration-and-verification.md) · [Sessions & Recovery](../features/auth/password-recovery-and-sessions.md) · [External Auth & MFA](../features/auth/external-auth-and-mfa.md) · [Onboarding](../features/auth/onboarding.md) · [Profile & Privacy](../features/auth/profile-and-privacy.md)
- **Learning:** [Catalog & Enrollment](../features/learning/catalog-and-enrollment.md) · [Lesson Player](../features/learning/lesson-player.md) · [Exercises & Practice](../features/learning/exercises-and-practice.md) · [Vocabulary & FSRS-5](../features/learning/vocabulary-and-srs.md) · [Grammar & Placement](../features/learning/grammar-and-placement.md)
- **Motivation:** [Dashboard & Progress](../features/motivation/dashboard-and-progress.md) · [XP, Streaks & Achievements](../features/motivation/xp-streaks-and-achievements.md)
- **AI Studio:** [AI Gateway & Safety](../features/ai/ai-gateway-and-safety.md) · [AI Translator](../features/ai/ai-translator.md) · [AI Tutor & Roleplay](../features/ai/ai-tutor-and-roleplay.md)
- **Admin & Mobile:** [Courses & Builder](../features/admin/courses-and-builder.md) · [Users & RBAC](../features/admin/users-and-rbac.md) · [Analytics & AI Ops](../features/admin/analytics-and-ai-management.md) · [Mobile & Offline](../features/mobile/mobile-app-and-offline.md)
