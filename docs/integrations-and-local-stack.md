# LangLab — Повна інструкція з налаштування інтеграцій та локального E2E-стеку

Цей документ охоплює повне налаштування всіх зовнішніх інтеграцій та локального середовища розробки LangLab:
1. [Локальний E2E-стек (Docker Compose + Pulumi for Docker)](#1-локальний-e2e-стек-docker-compose--pulumi-for-docker)
2. [Stripe Billing (Card, Apple Pay, Google Pay, Customer Portal і Webhooks)](#2-stripe-billing-card-apple-pay-google-pay-portal-і-webhooks)
3. [Google OIDC (Вхід через Google)](#3-google-oidc-вхід-через-google)
4. [Google Cloud Translation API v3 (EU Data Residency)](#4-google-cloud-translation-api-v3-eu-data-residency)
5. [AI, Embeddings, VectorStore та RAG](#5-ai-embeddings-vectorstore-та-rag)

---

## 1. Локальний E2E-стек (Docker Compose + Pulumi for Docker)

Локальний стек піднімає всі залежності для повноцінного E2E-тестування без хмарних витрат:
- **SQL Server 2022** (`localhost:14333`), **Redis 7** (`localhost:63799`), **Mailpit** (`http://localhost:8025`)
- **Azurite** (емулятор Azure Blob Storage для кешу TTS-аудіо, `http://127.0.0.1:10000`)
- **Piper Neural TTS** (`http://localhost:5055`) + автозавантаження іспанських голосів (`es_ES-davefx-medium`, `es_ES-sharvard-medium`)
- **Ollama** (`http://localhost:11434`) + автозавантаження й тюнінг моделей:
  - `langlab-chat` (`hf.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF:Q4_K_M`, `num_thread=6`)
  - `langlab-embed` (`hf.co/nomic-ai/nomic-embed-text-v1.5-GGUF:Q4_K_M`, 768-dim, `num_thread=6`)
- **EF Core Migrator**, **Content Importer** (93 ілюстровані уроки A1/A2/B1), **LangLab API + Angular SPA** (`http://localhost:5080`)

### Варіант A — Запуск через Docker Compose
```powershell
# 1. Ініціалізувати плейсхолдери секретів (одноразово)
.\infrastructure\scripts\configure-local-secrets.ps1 -InitOnly

# 2. Підняти повний локальний стек (інфраструктура + міграції + імпорт курсів + додаток)
docker compose --profile full up -d --build

# 3. Перевірити готовність
Invoke-RestMethod http://localhost:5080/health/ready
```

### Варіант B — Запуск через Pulumi for Docker (`.NET 11`)
```powershell
Set-Location infrastructure\pulumi-docker
$env:PULUMI_CONFIG_PASSPHRASE = "langlab-local-dev"
pulumi login --local
pulumi stack select local --create
pulumi up
```
> Усі зовнішні секрети (Google OIDC, Google Translation, Stripe) монтуються в контейнер виключно як read-only Docker Secrets (`/run/secrets/*`, `AddDockerSecrets()`) і ніколи не комітяться в git.

---

## 2. Stripe Billing (Card, Apple Pay, Google Pay, Portal і Webhooks)

### 2.1. Активація Card, Apple Pay та Google Pay у Sandbox / Production
LangLab використовує **Stripe Hosted Checkout** (`StripePaymentGateway`) без жорсткого `payment_method_types[]`, тому Stripe автоматично показує всі активні методи з **Payment Method Configuration** (Dynamic Payment Methods).

1. У **Stripe Dashboard** (Test/Sandbox або Live) → **Settings → Payments → Payment methods** переконайся, що увімкнено:
   - **Cards**
   - **Apple Pay**
   - **Google Pay**
   - **Link** (опційно)
2. Або через Stripe CLI:
   ```powershell
   stripe get /v1/payment_method_configurations
   stripe post /v1/payment_method_configurations/<pmc_id> `
     -d "card[display_preference][preference]=on" `
     -d "apple_pay[display_preference][preference]=on" `
     -d "google_pay[display_preference][preference]=on"
   ```
3. **Прямий перехід і конфігурація сторінки оплати через Stripe Dashboard (мінімум полів):**
   - Кнопка тарифу на `/pricing` **одразу перенаправляє користувача на Stripe Hosted Checkout (`checkout.stripe.com`)** без проміжних форм країни/VAT у LangLab.
   - `StripePaymentGateway` навмисно **не хардкодить `payment_method_types`**, передає `billing_address_collection=auto` та `locale=auto`, тому зовнішній вигляд і методи оплати повністю керуються зі **Stripe Dashboard** без деплою коду:
     - **Методи оплати:** **Settings → Payments → Payment methods** (вмикай/вимикай Card, Apple Pay, Google Pay, Link, BLIK, SEPA, Przelewy24, iDEAL тощо — зміни одразу з'являться на сторінці оплати).
     - **Брендинг сторінки:** **Settings → Branding** (логотип, іконка, кольори бренду й кнопок, шрифт, заокруглення).
     - **Промокоди:** **Product catalog → Coupons / Promotion codes** (`Billing:Stripe:AllowPromotionCodes=true` за замовчуванням).
     - **Додаткові поля (опційно через конфіг, за замовчуванням вимкнені для мінімального UX):**
       - `Billing:Stripe:PaymentMethodConfigurationId` — ID кастомної конфігурації `pmc_...` (порожньо = дефолтна з Dashboard).
       - `Billing:Stripe:BillingAddressCollection` — `auto` (за замовчуванням, мінімум полів) або `required`.
       - `Billing:Stripe:AutomaticTaxEnabled` — `false` за замовчуванням (`true` після налаштування Stripe Tax `head_office`).
       - `Billing:Stripe:TaxIdCollectionEnabled` — `false` за замовчуванням (`true` додає чекбокс «Купую як бізнес / VAT ID» прямо на сторінці Stripe).
       - `Billing:Stripe:PhoneNumberCollectionEnabled` — `false` за замовчуванням.
       - `Billing:Stripe:RequireTermsOfServiceConsent` — `false` за замовчуванням (`true` вмикає чекбокс умов Stripe після вказання Terms URL у **Settings → Checkout and Payment Links**).
   - **Примітки щодо гаманців:**
     - На `checkout.stripe.com` Apple Pay і Google Pay працюють **без реєстрації власного домену**.
     - **Apple Pay** відображається в Safari на macOS/iOS з доданою карткою в Wallet.
     - **Google Pay** відображається в Chrome/Edge із залогіненим Google-акаунтом і збереженою карткою.
   - Після завершення оплати `checkout.session.completed` автоматично підтягує `customer_details` (`country`, `name`, `email`, `tax_ids`) зі Stripe в `BillingCustomer` і формує інвойс.

### 2.2. Налаштування Customer Portal
У **Stripe Dashboard → Settings → Billing → Customer portal** увімкни й збережи налаштування порталу (дозвіл на перегляд інвойсів, оновлення картки, скасування підписки).
Після завершення першого Checkout `PaymentWebhookHandler` автоматично зберігає реальні `cus_...` (`BillingCustomer.ExternalCustomerId`) та `sub_...` (`Subscription.ExternalSubscriptionId`), після чого `POST /api/billing/portal` відкриває реальний Stripe Customer Portal.

### 2.3. Підключення секретів і Webhooks

#### Локально (Docker Compose + Pulumi Docker + Stripe CLI)
1. Авторизуйся у Stripe CLI: `stripe login`
2. Запиши ключі в локальні секрети (автоматично зчитує `whsec_...` зі Stripe CLI):
   ```powershell
   .\infrastructure\scripts\configure-local-secrets.ps1 `
     -StripeSecretKey "sk_test_<твій-ключ>" `
     -UseStripeCli
   docker restart langlab-app
   ```
3. Запусти локальний форвардинг webhook-ів:
   ```powershell
   stripe listen `
     --events checkout.session.completed,checkout.session.async_payment_succeeded,invoice.paid,invoice.payment_failed,customer.subscription.updated,customer.subscription.deleted,charge.refunded `
     --forward-to http://localhost:5080/api/billing/webhooks/stripe
   ```
4. Перевірка:
   - `GET http://localhost:5080/api/billing/status` → `{"provider":"stripe","paymentsEnabled":true}`
   - `stripe trigger checkout.session.completed` → у логах `stripe listen` має бути `[200] POST http://localhost:5080/api/billing/webhooks/stripe`.

#### У хмарі (Azure Dev / Staging / Prod через Pulumi)
```powershell
.\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev -SkipGitHub -SkipGoogle
```
Скрипт автоматично створює Stripe Webhook Endpoint на `https://<ca-fqdn>/api/billing/webhooks/stripe` (для всіх 7 подій життєвого циклу підписки) і зберігає `stripeSecretKey` + `stripeWebhookSecret` у зашифрованих Pulumi-секретах → Azure Key Vault.

Для приймання оплат потрібні обидва секрети `Billing:Stripe:SecretKey` і `Billing:Stripe:WebhookSecret`. За відсутності одного з них API повертає `paymentsEnabled=false`. Для наявних webhook endpoints перевірте підписку на всі перелічені події. Зміни у скрипті створення діють лише для нових endpoints. Для наскрізної перевірки оформіть підписку через сторінку тарифів у Stripe Sandbox. Подія з `stripe trigger` не пов’язана з локальною сесією.

#### Повтор Checkout і звірка подій

1. Перед випуском застосуйте міграцію Billing `20261214192454_PersistCheckoutIntentsAndWebhookRetries`. Оновіть клієнт і API разом. Якщо в базі є наміри Checkout або незавершена звірка з новими даними, відкат міграції зупиниться з помилкою SQL `51007`. Збережіть історію й виправте код на сумісній схемі.
2. Для кожної нової спроби оплати передайте один `Idempotency-Key` у `POST /api/billing/checkout`. Рекомендовано UUID. Допускається від 1 до 255 видимих ASCII-символів без пробілів і ком. Angular зберігає ключ у `sessionStorage` для користувача, тарифу й періоду. Якщо сховище недоступне, повтор можливий до перезавантаження сторінки.
3. Після втрати відповіді або `409 billing.checkout_in_progress` повторіть запит з тим самим ключем і параметрами. Після аварійної зупинки обробника зачекайте до двох хвилин. Один намір завжди має один [ключ Stripe](https://docs.stripe.com/api/idempotent_requests). LangLab відтворює результат до 23 годин або до ранішого завершення сесії. Прострочений ключ не створює нової сесії. Планове очищення прибирає URL та залишкову масковану IP-адресу.
4. Для `billing.checkout_confirmed` перевірте статус підписки у профілі. Для `billing.checkout_expired` і `billing.checkout_key_conflict` перевірте попередню оплату перед початком нового Checkout. Заміна ключа створює окремий намір.
5. Дозвольте серверному ключу Stripe читати [події Events API](https://docs.stripe.com/api/events/retrieve). Воркер вибирає до 16 квитанцій `PendingReconciliation` кожні 15 секунд. Перед запитом зберігає номер спроби й час наступної перевірки. Інтервал зростає від 15 секунд. Після збою інша репліка продовжує за цим розкладом. Для `PendingPlanSync` доставку прав повторює Outbox.
6. Переглядайте [ConsistencyReport.sql](../src/backend/diagnostics/ConsistencyReport.sql) після міграції та при розборі збоїв. Якщо `RequiresReview = 1`, звірте ідентифікатор, тип і об’єкт події зі Stripe та зв’язок з локальною угодою. Причиною може бути відсутність події, розбіжність даних або вичерпання 16 спроб. Stripe надає доступ до подій за останні 30 днів. Для наміру без сесії шукайте в Stripe метадані `checkoutIntentId` за локальним ID без дефісів. Після усунення причини можна повторно доставити початкову підписану подію. Не надавайте доступ вручну за фактом перенаправлення браузера.

### 2.4. Підтримувані події Stripe Webhooks (`PaymentWebhookHandler`)
| Подія Stripe | Дія в LangLab |
| --- | --- |
| `checkout.session.completed` | За підтвердженої оплати або нульової суми без необхідності оплати пов’язує угоду й рахунок та ставить оновлення доступу в Outbox. За статусу `unpaid` очікує наступної події. |
| `checkout.session.async_payment_succeeded` | Підтверджує [відкладений платіж](https://docs.stripe.com/api/events/types). Повторна подія для вже активованої сесії не дублює рахунок. |
| `invoice.paid` | Оновлює період активної підписки після рекурентного списання |
| `invoice.payment_failed` | Переводить підписку у `PastDue` з 5-денним grace period |
| `customer.subscription.updated` | Синхронізує `cancel_at_period_end`, статус (`active`/`past_due`/`canceled`) та дати періоду |
| `customer.subscription.deleted` | Негайно скасовує підписку та повертає план користувача на `free` |
| `charge.refunded` | Позначає інвойс `Refunded`, виписує Credit Note та відкликає платні права |

---

## 3. Google OIDC (Вхід через Google)

### 3.1. Налаштування в Google Cloud Console
1. Відкрий **Google Cloud Console → APIs & Services → Credentials**.
2. Налаштуй **OAuth consent screen** (External або Internal, scopes: `openid`, `email`, `profile`).
3. Створи **OAuth 2.0 Client ID** типу **Web application** та додай **Authorized redirect URIs**:
   - Локально (Docker): `http://localhost:5080/api/auth/oidc/google/callback`
   - Локально (Angular dev): `http://localhost:4200/api/auth/oidc/google/callback`
   - Azure Dev: `https://<ca-fqdn>/api/auth/oidc/google/callback`
4. Скопіюй **Client ID** (`*.apps.googleusercontent.com`) і **Client Secret** (`GOCSPX-...`).

### 3.2. Підключення та перевірка
```powershell
.\infrastructure\scripts\configure-local-secrets.ps1 `
  -GoogleClientId "<client-id>.apps.googleusercontent.com" `
  -GoogleClientSecret "GOCSPX-<secret>"
docker restart langlab-app
```
Перевірка:
- `GET http://localhost:5080/api/auth/oidc/providers` → `google: { enabledByFlag: true, configured: true, ready: true }`
- `GET http://localhost:5080/api/auth/oidc/google/authorize` → `302` на `https://accounts.google.com/o/oauth2/v2/auth?...`

---

## 4. Google Cloud Translation API v3 (EU Data Residency)

LangLab використовує **Cloud Translation API v3** виключно через EU-хост **`https://translate-eu.googleapis.com`** і регіон **`europe-west1`** (`TranslationEndpoints` + `GoogleTranslationProvider`).

### 4.1. Налаштування в Google Cloud Console
1. Створи або вибери GCP-проєкт і скопіюй **Project ID** (напр. `langlab-eu`).
2. Прив'яжи Billing Account (перші **500 000 символів/місяць** безкоштовні).
3. Увімкни **Cloud Translation API** (**APIs & Services → Library → Cloud Translation API → Enable**).
4. Створи Service Account (**IAM & Admin → Service Accounts**), надай мінімальну роль **`Cloud Translation API User`** (`roles/cloudtranslate.user`).
5. На вкладці **Keys → Add key → Create new key → JSON** завантаж JSON-файл ключа (не додавай його в git!).

### 4.2. Підключення та перевірка
**Локально:**
```powershell
.\infrastructure\scripts\configure-local-secrets.ps1 `
  -GoogleTranslationProject "<gcp-project-id>" `
  -GoogleServiceAccountPath "C:\path\to\google-translate-sa.json"
docker restart langlab-app
```
**У хмарі (Pulumi):**
```powershell
.\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev -SkipGitHub -SkipGoogle -SkipStripe -GoogleTranslation
```
**Перевірка:**
- Виклич як адміністратор `POST http://localhost:5080/api/admin/ai/translations/providers/Google/test` — має повернути переклад `"Good morning"` → іспанською через `translate-eu.googleapis.com`.
- Щоб зробити Google пріоритетним провайдером (перед Azure/AI), вистав `priority: 1` у `/app/admin/ai` або через `PUT /api/admin/ai/translations/providers/Google`.

---

## 5. AI, Embeddings, VectorStore та RAG

Архітектура AI побудована на **`.NET 11`**, **`Microsoft.Extensions.AI`**, **`Microsoft.Agents.AI 1.29.0`**, **`CommunityToolkit.VectorData`** (`AzureCosmosDB` + `InMemory`) і **`Microsoft.ML.Tokenizers`** (`o200k_base`):

| Компонент | Локально (Docker) | Production (Azure EU) |
| --- | --- | --- |
| Chat LLM (`IChatClient`) | `Ai:Provider=OpenAiCompatible` (`http://ollama:11434/v1`, `langlab-chat`) | `Ai:Provider=AzureOpenAI` (`swedencentral`, Managed Identity) |
| Embeddings (`IEmbeddingGenerator`) | `Ai:Embeddings:Provider=OpenAiCompatible` (`langlab-embed`, 768-dim) | `Ai:Embeddings:Provider=AzureOpenAI` (`text-embedding-3-small`, 1536-dim) |
| VectorStore (`VectorStore`) | `Knowledge:Provider=InMemory` (`InMemoryVectorStore` + переданий `IEmbeddingGenerator`) | `Knowledge:Provider=CosmosNoSql` (`CosmosVectorStore` — чисте сховище + переданий `IEmbeddingGenerator`) |
| RAG Search | Hybrid RRF (k=60): VectorStore cosine + SQL full-text, `<untrusted_lesson_source>` | Hybrid RRF (k=60): Cosmos VectorStore + SQL full-text |

### Реіндексація бази знань (RAG)
```powershell
# Авторизуйся як admin@langlab.local і запусти індексацію опублікованих уроків у VectorStore:
POST http://localhost:5080/api/admin/ai/knowledge/reindex
GET  http://localhost:5080/api/admin/ai/knowledge/stats
```
