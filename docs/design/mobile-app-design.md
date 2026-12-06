# Дизайн та архітектура мобільного застосунку LangLab (iOS & Android)

## 1. Архітектурне рішення: Angular 22 + Capacitor vs .NET MAUI

| Критерій | **Angular 22 + Capacitor (Рекомендовано)** | **.NET MAUI (.NET 11)** |
| :--- | :--- | :--- |
| **Перевикористання коду LangLab** | **85–95%**: спільні `<ll-*>` UI-компоненти, 1 438 ключів i18n (`uk`/`en`), `@ngrx/signals`, рендерер блоків уроків (`UiLessonHandbook`), вправи, FSRS-картки, AI-інструменти та SignalR-стрімінг | **0% UI** (повна переробка всіх екранів і стану в XAML/C#; перевикористовуються лише DTO-контракти з `.NET` бекенду) |
| **Консистентність CMS-уроків** | Нові типи блоків у CMS Block Studio автоматично працюють на Web, iOS і Android без дублювання | Кожен новий блок або тип вправи потрібно дублювати вручну у MAUI |
| **Нативні можливості (iOS / Android)** | Повний доступ через офіційні Capacitor-плагіни: Push (FCM/APNs), Face ID / Biometrics + Keychain/Keystore, Google/Apple Sign-In, Haptics, Audio/Microphone, App Links, In-App Purchases (RevenueCat / StoreKit / Google Play Billing) | Прямий доступ до нативних API iOS/Android через C# |
| **Швидкість виходу в App Store / Google Play** | **Найшвидша (3–5 тижнів)** для однієї команди, один цикл релізів | **3–5 місяців** (окремий фронтенд + специфічні нюанси верстки iOS/Android у MAUI) |
| **Підтримка** | Єдина кодова база UI (Web + Mobile) | Дві незалежні UI-кодові бази |

**Висновок архітектора:** оскільки LangLab уже має сучасний **Angular 22 + Tailwind CSS v4** фронтенд із єдиною дизайн-системою, рекомендація №1 — **Angular 22 + Capacitor 7** (з адаптивною мобільною оболонкою, 5-вкладковим bottom tab bar, safe-area підтримкою `env(safe-area-inset-*)`, нативними жестами й Haptics). Офлайн-завантаження курсів **не входить** у скоуп мобільного застосунку — акцент на швидкому онлайн-досвіді, пуш-сповіщеннях, голосовій практиці та щоденному навчанні.

---

## 2. Мобільна навігація та візуальні макети (LangLab Design System v2)

- **Основна палітра:** Indigo `#5B50E8`, Soft Indigo `#EFEFFF`, Warm Amber `#F5A623` (streak / XP), Success Green `#16A34A`, Canvas `#F7F8FC`, Surface `#FFFFFF`.
- **Нижня навігація (Bottom Tab Bar, 5 пунктів, прихована в Focus Mode):**
  1. `Головна` (Dashboard + сьогоднішній AI-план + продовжити урок)
  2. `Шлях` (CEFR-карта модулів і курсів)
  3. `AI` (AI-викладач, рольові діалоги, перекладач, тренер вимови)
  4. `Словник` (Словник + SRS-картки FSRS-5)
  5. `Профіль` (Налаштування, Push, Face ID, 2FA, підписка)
- **Доступність (WCAG AA Mobile):** мінімальний розмір інтерактивних елементів `44×44pt`, повна підтримка VoiceOver/TalkBack, динамічного масштабування шрифтів та `prefers-reduced-motion`.

### Макет 1 — Головна та «Мій шлях» (CEFR Learning Path)
![Головна та Мій шлях](screens/mobile/mobile-home-path-uk.jpg)

### Макет 2 — Режим фокусу: Урок (Tap-to-Translate + TTS) та Інтерактивна практика
![Урок та Практика](screens/mobile/mobile-lesson-practice-uk.jpg)

### Макет 3 — AI-викладач та AI Тренер вимови (мікрофон + оцінка)
![AI-викладач та Вимова](screens/mobile/mobile-ai-speaking-uk.jpg)

### Макет 4 — Вхід (Google / Apple / Face ID) та Профіль / Push-налаштування
![Вхід та Профіль](screens/mobile/mobile-auth-profile-uk.jpg)
