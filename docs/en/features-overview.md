# Platform Feature Map

**Language / Мова:** [Українська](../features-overview.md) | **English**

This document maps all capabilities of **LangLab**, showing how user flows connect across modules and linking to detailed feature specifications.

---

## 1. End-to-End Learner Journey

```mermaid
flowchart LR
    Guest["Guest\nLanding (/) · Language Demo (/learn/es)\nPublic Catalog (/courses)"]
    Auth["Register / Sign In\nEmail+Password · Google OIDC · MFA"]
    Onb["Onboarding (/app/onboarding)\nGoal · Pace · Placement Test"]
    Dash["Student Dashboard (/app)\nActive Course · Today's Plan · Streak · XP"]
    Learn["Handbook Lessons (/app/lessons/:id)\nStructured Blocks · TTS · Tap-to-Translate"]
    Practice["Practice & Vocabulary\n13 Modes · Mistakes · FSRS-5"]
    AI["AI Studio (Pro/Team)\nTutor · Translator · Roleplay · Writing · Speaking"]
    Social["Motivation & Community\nAchievements · Leagues · Teams"]

    Guest --> Auth --> Onb --> Dash
    Dash --> Learn --> Practice --> Dash
    Dash --> AI --> Practice
    Practice --> Social
```

---

## 2. Public Portal & Billing

| Feature | Routes | Summary | Spec |
|---|---|---|---|
| **Landing Page** | `/` | Warm Spanish showcase with Day/Night watercolor artwork and quick-start onboarding | [landing-and-demo.md](../features/public/landing-and-demo.md) |
| **Language Demo** | `/learn/:languageSlug` | Interactive demo lesson without sign-up + rate-limited guest contextual translator | [landing-and-demo.md](../features/public/landing-and-demo.md) |
| **Public Catalog** | `/courses`, `/courses/:slug` | Filterable catalog by level and **Program** (`Course.Program`), with open demo preview lessons | [catalog-and-enrollment.md](../features/learning/catalog-and-enrollment.md) |
| **Pricing & Billing** | `/pricing`, `/pricing/success`, `/pricing/cancel` | `Free`, `Premium (Pro)`, `Team` (monthly/annual), EU VAT calculation, PDF invoices, Stripe / Dev checkout, Customer Portal | [pricing-and-subscriptions.md](../features/public/pricing-and-subscriptions.md) |

---

## 3. Core Learning Loop (`Content` Module)

- **Courses & Programs (`Course.Program`):** Multiple distinct programs can coexist at the same proficiency level (e.g., *"Full Foundation"*, *"Life & Travel"*, *"Career & Fluency"*) without over-emphasizing CEFR labels. Card clicks open `courses/{slug}`; CTA buttons jump straight into the next lesson (*Continue*) once started.
- **Interactive Handbook Lessons (`UiLessonHandbook`):** JSON v2 lessons composed of Theory, Conjugation Tables, Voiced Dialogues, Example Cards, Callouts, Alphabet/Phonetics, Quizzes, Gap-Fill Exercises, Checklists, Media, and Missions.
- **Tap-to-Translate (`UiInteractiveText` + `UiWordContextMenu`):** Click any Spanish word for contextual translation, lemma, example, neural TTS playback, and 1-click saving to personal vocabulary.
- **Practice Center (13 Modes + Mistakes Review):** Multiple choice, fill-in-blank (with diacritic palette), true/false, word order, matching, translation, verb conjugation, audio dictation, reading comprehension, error correction, free writing, roleplay prompt, and spoken response — graded server-side with Spanish text normalization.
- **FSRS-5 Vocabulary & Grammar:** Personal `Lexeme` dictionary with FSRS-5 spaced-repetition flashcards (`Again / Hard / Good / Easy`), word-match game, grammar reference library with instant topic drills (`grammar:<slug>`), and onboarding placement test.
- **Motivation & Community:** Dashboard with today's AI study plan tasks (`/app/ai/study-plan`), XP, language streaks, Streak Freeze, achievements, weekly leaderboards (`/app/community`), and team workspaces (`/app/teams`).

---

## 4. AI Studio (`Ai` Module — 8 Agents + RAG)

| Workspace | Route | Entitlement | Capabilities |
|---|---|---|---|
| **AI Tutor** | `/app/ai-tutor` | `ai.tutor` | Conversational tutor (practice, grammar, conversation, correction) with SignalR streaming (`/hubs/ai-tutor`) + REST fallback, tips & vocab extraction |
| **Contextual Translator** | `/app/ai/translator` | `ai.translator` | Context-aware translation with grammar breakdown, examples, alternatives, and searchable history |
| **Exercise Generator** | `/app/ai/generator` | `ai.exercise_generator` | Generates custom exercise sets by topic/level and launches private practice sessions |
| **AI Roleplay** | `/app/ai/roleplay` | `ai.roleplay` | Scenario missions (restaurant, airport, doctor, job interview) with turn-by-turn feedback and final scoring |
| **Writing Review** | `/app/ai/writing` | `ai.writing_review` | Exact span error highlighting, grammar explanations, improved rewrite, and scoring |
| **AI Study Plan** | `/app/ai/study-plan` | `ai.tutor` | Weekly schedule tailored to daily minutes budget; accepted tasks surface on the Student Dashboard |
| **Speaking Coach** | `/app/ai/speaking` | `ai.pronunciation` | `MediaRecorder` audio capture (with graceful text fallback when mic is denied), pronunciation feedback & GDPR audio deletion |
| **RAG Knowledge & Workflows** | `/api/ai/knowledge/*` | Authenticated | Course knowledge chunk search and explain-and-practice workflows |

---

## 5. Admin Console (`/admin`)

```mermaid
flowchart TB
    Admin["Admin Console (/admin)\nguard: adminConsoleGuard (Staff Roles)"]

    Overview["Overview (/admin)\nKPIs · 14-Day Activity · Level Distribution"]
    Courses["Courses & Lesson Builder (/admin/courses)\nPrograms · Modules · Drag&Drop Handbook Blocks · Preview"]
    Studio["AI Course Studio (/admin/courses/ai-studio)\nPPTX/DOCX/PDF Import -> AI Curriculum Drafting"]
    Bank["Exercise Bank (/admin/exercises) · Media (/admin/media)\nContent Ops (/admin/content-ops): JSON Import/Export & Reports"]
    Users["Users (/admin/users) · Roles (/admin/roles)\nStatus · Session Revocation · Scoped RBAC"]
    AiOps["AI Ops (/admin/ai)\nPrompt Versioning · Playground · Logs · Safety · RAG Reindex"]
    Analytics["Analytics (/admin/analytics)\nKPIs · Revenue · Top Courses · GDPR Cohort Suppression (n < 5)"]
    SysOps["System Ops (/admin/system) · Settings (/admin/settings)\nHealth · Storage · Jobs · Feature Flags · Audit · Refunds"]

    Admin --> Overview
    Admin --> Courses --> Studio
    Admin --> Bank
    Admin --> Users
    Admin --> AiOps
    Admin --> Analytics
    Admin --> SysOps
```
