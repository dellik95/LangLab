# Platform Feature Map & Live Screenshots

**Language / Мова:** [Українська](../features-overview.md) | **English**

This document maps all capabilities of **LangLab**, visualizes the end-to-end learner journey, and showcases real screenshots captured directly from the live application (`1440×900`).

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
    AI["AI Studio (Pro/Ultra/Team)\nTutor · Translator · Roleplay · Writing · Speaking"]
    Social["Motivation & Community\nAchievements · Leagues · Teams"]

    Guest --> Auth --> Onb --> Dash
    Dash --> Learn --> Practice --> Dash
    Dash --> AI --> Practice
    Practice --> Social
```

---

## 2. Public Portal, Day/Night Themes & Auth

| Feature | Routes | Summary |
|---|---|---|
| **Landing Page** | `/` | Warm Spanish showcase with Day/Night watercolor artwork (sunlit day in Light theme, starry night in Dark theme) |
| **Language Demo** | `/learn/:languageSlug` | Interactive demo lesson without sign-up + rate-limited guest contextual translator |
| **Public Catalog** | `/courses`, `/courses/:slug` | Filterable catalog by level and **Program** (`Course.Program`), with open demo preview lessons |
| **Authentication** | `/auth/login`, `/auth/register` | Full-bleed Day/Night split layout, Email+Password, Google OIDC, MFA (TOTP) |
| **Pricing & Billing** | `/pricing`, `/pricing/success`, `/pricing/cancel` | `Free`, `Pro` and `Ultra` (monthly/annual), `Team` (custom quote), EU VAT calculation, PDF invoices, Stripe Checkout |

### Public Landing (Light & Dark Themes)
![LangLab Landing — Light Theme](../screenshots/landing-light.png)
![LangLab Landing — Dark Theme](../screenshots/landing-dark.png)

### Sign In Page
![LangLab Sign In](../screenshots/login-light.png)

---

## 3. Student Cabinet & Core Learning Loop (`Content` Module)

### 3.1. Student Dashboard (`/app`)
Resume current course, today's AI study plan tasks (`/app/ai/study-plan`), XP, language streaks, weekly activity chart, and quick links.

![LangLab Student Dashboard](../screenshots/dashboard-light.png)

### 3.2. Course Catalog with Programs & Automatic Offline (`/app/courses`)
- **Multiple Programs per Level (`Course.Program`):** Coexisting tracks at the same level (e.g., *"Повна базова програма"*, *"Життя та подорожі"*, *"Кар’єра та вільне спілкування"*) without over-emphasizing CEFR labels.
- **Navigation:** Card click opens `courses/{slug}`; CTA button jumps directly into the active/next lesson (*Continue*) once started.
- **Automatic Offline Mode (PWA):** For Pro/Ultra/Team subscribers, published courses cache and refresh automatically in `IndexedDB` in the background, showing only the clean `Offline` badge.

![LangLab Course Catalog](../screenshots/catalog-light.png)
![LangLab Course Detail with Modules & Offline Badge](../screenshots/course-detail-light.png)

### 3.3. Interactive Handbook Lessons & Tap-to-Translate (`/app/lessons/:id`)
JSON v2 lessons (Theory, Conjugation Tables, Voiced Dialogues, Callouts, Flashcards, Quizzes, Gap-Fill, Checklists, Missions) + click any Spanish word for instant translation, neural TTS playback, and 1-click save to personal FSRS-5 vocabulary.

![LangLab Interactive Lesson Player](../screenshots/lesson-player-light.png)

### 3.4. Practice Center (13 Modes + Mistakes Review, `/app/practice`)
Multiple choice, fill-in-blank (with diacritic palette `á é í ó ú ü ñ ¿ ¡`), true/false, word order, matching, translation, verb conjugation, audio dictation (TTS), reading comprehension, error correction, free writing, roleplay prompt, and spoken response — plus FSRS-5 Vocabulary (`/app/vocabulary`), Grammar Library (`/app/grammar`), Achievements (`/app/achievements`), Community Leagues (`/app/community`), and Teams (`/app/teams`).

![LangLab Practice Center](../screenshots/practice-center-light.png)

---

## 4. AI Studio (`Ai` Module — 8 Agents + RAG)

| Workspace | Route | Entitlement | Capabilities |
|---|---|---|---|
| **AI Tutor** | `/app/ai-tutor` | `ai.tutor` | 4 modes (practice, grammar, conversation, correction), SignalR streaming (`/hubs/ai-tutor`) + REST fallback, tips & vocab extraction |
| **Contextual Translator** | `/app/ai/translator` | Authenticated | Stored and machine translations. AI generation with learning notes requires `ai.translator` |
| **Exercise Generator** | `/app/ai/generator` | `ai.exercise_generator` | Generates custom exercise sets by topic/level and launches private practice sessions |
| **AI Roleplay** | `/app/ai/roleplay` | `ai.roleplay` | Scenario missions (restaurant, airport, doctor, job interview) with turn-by-turn feedback & scoring |
| **Writing Review** | `/app/ai/writing` | `ai.writing_review` | Exact span error highlighting, grammar explanations, improved rewrite & scoring |
| **AI Study Plan** | `/app/ai/study-plan` | `ai.tutor` | Weekly schedule tailored to daily minutes budget; accepted tasks appear on the Student Dashboard |
| **Speaking Coach** | `/app/ai/speaking` | `ai.pronunciation` | `MediaRecorder` audio capture (with text fallback), pronunciation feedback & GDPR audio deletion |
| **RAG Knowledge** | `/api/ai/knowledge/*` | Authenticated | Course knowledge chunk search and explain-and-practice workflows |

![LangLab AI Tutor](../screenshots/ai-tutor-light.png)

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

![LangLab Admin Overview](../screenshots/admin-overview-light.png)
![LangLab Admin Courses & Programs](../screenshots/admin-courses-light.png)
