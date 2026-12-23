# LangLab — Повна інструкція з налаштування інтеграцій та локального E2E-стеку

Цей документ охоплює повне налаштування всіх зовнішніх інтеграцій та локального середовища розробки LangLab:
1. [Локальний E2E-стек (Pulumi for Docker)](#1-локальний-e2e-стек-pulumi-for-docker)
2. [Stripe Billing (Card, Apple Pay, Google Pay, Customer Portal і Webhooks)](#2-stripe-billing-card-apple-pay-google-pay-portal-і-webhooks)
3. [Google OIDC (Вхід через Google)](#3-google-oidc-вхід-через-google)
4. [Google Cloud Translation API v3 (EU Data Residency)](#4-google-cloud-translation-api-v3-eu-data-residency)
5. [AI, Embeddings, VectorStore та RAG](#5-ai-embeddings-vectorstore-та-rag)

---

## 1. Локальний E2E-стек (Pulumi for Docker)

[Інструкція запуску](../infrastructure/local/README.md) описує налаштування нового стека й підключення наявних томів. Для першого запуску нової БД виконайте `./deploy.ps1 desktop -Apply -Initialize -ImportContent`. Для оновлення без повторної публікації матеріалів виконайте `./deploy.ps1 desktop -Apply`. Відкриті налаштування зберігаються у `.env`, секрети — у зашифрованій [конфігурації Pulumi](../infrastructure/local/README.md#desktop-secrets).

[Локальні перевірки CI](../infrastructure/ci/README.md) запускаються ізольовано і не потребують доступу до БД розробника.

---

## 2. Stripe Billing (Card, Apple Pay, Google Pay, Portal і Webhooks)

### 2.1. Активація Card, Apple Pay та Google Pay у Sandbox / Production
LangLab підтримує **Stripe Embedded Checkout** на `/pricing` і перехід до Stripe Hosted Checkout. Обидва режими використовують один обробник платежів і підписані події Stripe.

Для вбудованої форми потрібен публічний ключ з того самого акаунта й режиму, що й серверний ключ. У конфігурації Pulumi це `stripePublishableKey`.

Клієнт читає `embeddedCheckoutEnabled` з `GET /api/billing/status`. Якщо опцію ввімкнено, він передає `embedded=true` і поточну тему через `darkMode` у `POST /api/billing/checkout`. API створює [сесію Stripe](https://docs.stripe.com/api/checkout/sessions/create) з `ui_mode=embedded_page`, `redirect_on_completion=if_required` та локальним `return_url`. Фон, колір кнопки, заокруглення й шрифт задаються для окремої сесії. Stripe керує полями картки й може відкривати сторінку платіжного провайдера для додаткового підтвердження.

Відповідь містить або `checkoutUrl`, або `embeddedCheckout` із публічним ключем і `clientSecret`. Секрет сесії передається лише Stripe.js і не записується в SQL, URL чи сховище браузера. Для повторного запиту того самого користувача з тим самим ключем API [читає прив’язану сесію](https://docs.stripe.com/api/checkout/sessions/retrieve). Для обмеженого ключа потрібен також дозвіл на читання Checkout Sessions. Завершення форми відкриває сторінку результату. Доступ змінюється після обробки підписаної події.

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
3. **Налаштування оплати**
   - Кнопка тарифу на `/pricing` відкриває форму Stripe для обраного періоду. Адресу та податкові дані за потреби збирає Stripe.
   - `StripePaymentGateway` передає `billing_address_collection=auto` та `locale=auto`. Доступні методи оплати й промокоди налаштовуються в Stripe Dashboard.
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
     - Для вбудованої форми [зареєструйте домени платіжних методів](https://docs.stripe.com/payments/payment-methods/pmd-registration) у відповідному середовищі Stripe. Перевірте доступність гаманців на цільовому пристрої.
     - **Apple Pay** відображається в Safari на macOS/iOS з доданою карткою в Wallet.
     - **Google Pay** відображається в Chrome/Edge із залогіненим Google-акаунтом і збереженою карткою.
   - Після завершення оплати `checkout.session.completed` автоматично підтягує `customer_details` (`country`, `name`, `email`, `tax_ids`) зі Stripe в `BillingCustomer` і формує інвойс.

### 2.2. Налаштування Customer Portal
У **Stripe Dashboard → Settings → Billing → Customer portal** увімкни й збережи налаштування порталу (дозвіл на перегляд інвойсів, оновлення картки, скасування підписки).
Після завершення першого Checkout `PaymentWebhookHandler` автоматично зберігає реальні `cus_...` (`BillingCustomer.ExternalCustomerId`) та `sub_...` (`Subscription.ExternalSubscriptionId`), після чого `POST /api/billing/portal` відкриває реальний Stripe Customer Portal.

### 2.3. Підключення секретів і Webhooks

Ціну Team узгоджують окремо. Вкажіть адресу для звернень у `Billing__TeamContactEmail` (типово `teams@langlab.eu`). Checkout приймає Pro та Ultra. Квота токенів кожного агента задається в `Billing:MonthlyTokensPerAgent`. Власник Team використовує квоту Team, кожен учасник має свій тариф.

#### Локально (Pulumi Docker + Stripe CLI)

Для пересилання подій задай у локальному `.env` параметри `Billing__Provider=Stripe` і `LANGLAB_STRIPE_LISTENER=true`. Введи тестові ключі одного Sandbox у захищені поля. Якщо вони вже є в Pulumi, виконай лише останні дві команди.

```powershell
./infrastructure/scripts/configure-local-secrets.ps1 -Name stripeSecretKey
./infrastructure/scripts/configure-local-secrets.ps1 -Name stripePublishableKey
./infrastructure/scripts/configure-local-secrets.ps1 -UseStripeCli
./deploy.ps1 desktop -Apply
```

Контейнер звіряє ключ підпису з Pulumi й пересилає сім підтримуваних подій до `http://app:8080/api/billing/webhooks/stripe`. Не запускай одночасно другий слухач. Після зміни Sandbox повтори синхронізацію через `-UseStripeCli`. При `LANGLAB_STRIPE_LISTENER=false` цей контейнер не запускається.

#### У хмарі (Azure Dev / Staging / Prod через Pulumi)
```powershell
.\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev -SkipGitHub -SkipGoogle
```
Скрипт автоматично створює Stripe Webhook Endpoint на `https://<ca-fqdn>/api/billing/webhooks/stripe` (для всіх 7 подій життєвого циклу підписки) і зберігає `stripeSecretKey` + `stripeWebhookSecret` у зашифрованих Pulumi-секретах → Azure Key Vault.

Для приймання оплат потрібні обидва секрети `Billing:Stripe:SecretKey` і `Billing:Stripe:WebhookSecret`. За відсутності одного з них API повертає `paymentsEnabled=false`. Для наявних webhook endpoints перевірте підписку на всі перелічені події. Зміни у скрипті створення діють лише для нових endpoints. Для наскрізної перевірки оформіть підписку через сторінку тарифів у Stripe Sandbox. Подія з `stripe trigger` не пов’язана з локальною сесією.

#### Повтор Checkout і звірка подій

1. Перед випуском застосуйте міграцію Billing `20261214192454_PersistCheckoutIntentsAndWebhookRetries`. Оновіть клієнт і API разом. Якщо в базі є наміри Checkout або незавершена звірка з новими даними, відкат міграції зупиниться з помилкою SQL `51007`. Збережіть історію й виправте код на сумісній схемі.
2. Для кожної нової спроби оплати передайте один `Idempotency-Key` у `POST /api/billing/checkout`. Рекомендовано UUID. Допускається від 1 до 255 видимих ASCII-символів без пробілів і ком. Angular зберігає ключ у `sessionStorage` для користувача, тарифу, періоду й режиму Checkout. Для вбудованої форми ключ фіксує тему першого запиту. Якщо сховище недоступне, повтор можливий до перезавантаження сторінки.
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
./infrastructure/scripts/configure-local-secrets.ps1 -Name googleOidcClientId
./infrastructure/scripts/configure-local-secrets.ps1 -Name googleOidcClientSecret
./deploy.ps1 desktop -Apply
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
./infrastructure/scripts/configure-local-secrets.ps1 -Name googleTranslationProject
./infrastructure/scripts/configure-local-secrets.ps1 -Name googleTranslationServiceAccountJson -FromFile "$HOME/google-translate-sa.json"
./deploy.ps1 desktop -Apply
```
**У хмарі (Pulumi):**
```powershell
.\infrastructure\scripts\configure-deployment-secrets.ps1 -Environment dev -SkipGitHub -SkipGoogle -SkipStripe -GoogleTranslation
```
**Перевірка:**
- Виклич як адміністратор `POST http://localhost:5080/api/admin/ai/translations/providers/Google/test` — має повернути переклад `"Good morning"` → іспанською через `translate-eu.googleapis.com`.
- Щоб зробити Google пріоритетним провайдером (перед Azure/AI), вистав `priority: 1` у `/app/admin/ai` або через `PUT /api/admin/ai/translations/providers/Google`.

---

### Квота хмарних перекладів

`Billing:MonthlyTranslationCharacters` задає ліміт символів за тарифом, `Translation:MonthlyCharacterLimit` обмежує весь стек. Облік ведеться за календарний місяць UTC. Резервування перед кожним HTTP-запитом охоплює повтори й перемикання провайдера. Кеш та локальна модель не витрачають ці символи. Для AI діють окремі права й ліміти токенів.

## 5. AI, Embeddings, VectorStore та RAG

Архітектура AI побудована на **`.NET 11`**, **`Microsoft.Extensions.AI`**, **`Microsoft.Agents.AI 1.29.0`**, **`CommunityToolkit.VectorData`** (`AzureCosmosDB` + `InMemory`) і **`Microsoft.ML.Tokenizers`** (`o200k_base`):

| Компонент | Локально (Docker) | Production (Azure EU) |
| --- | --- | --- |
| Chat LLM (`IChatClient`) | `AI:Provider=Ollama` (`http://host.docker.internal:11434/v1` — host Ollama Desktop, `qwen2.5:3b`) | `AI:Provider=AzureAI` (`swedencentral`, Managed Identity) |
| Embeddings (`IEmbeddingGenerator`) | `AI:EmbeddingProvider=Ollama` (`nomic-embed-text`, 768-dim) | `AI:EmbeddingProvider=AzureAI` (`text-embedding-3-small`, 1536-dim) |
| VectorStore (`VectorStore`) | `Knowledge:Provider=InMemory` (`InMemoryVectorStore` + переданий `IEmbeddingGenerator`) | `Knowledge:Provider=CosmosNoSql` (`CosmosVectorStore` — чисте сховище + переданий `IEmbeddingGenerator`) |
| RAG Search | Hybrid RRF (k=60): VectorStore cosine + SQL full-text, `<untrusted_lesson_source>` | Hybrid RRF (k=60): Cosmos VectorStore + SQL full-text |

### Налаштування AI

[appsettings.json](../src/backend/LangLab.Api/appsettings.json) містить спільні параметри `AI:Timeout` у секундах і `AI:Retry`. Ліміт охоплює один крок агента разом із повторами. Значення 0 залишає час очікування з версії агента й типовий тайм-аут SDK. Клієнт чату не виконує додаткових повторів у SDK.

`AI:Provider` вибирає чат, а `AI:EmbeddingProvider` окремо вибирає генератор векторів. Обидва читають параметри свого провайдера з `AI:Ollama`, `AI:AzureAI` або `AI:OpenAI`. `Model` і `EmbeddingModel` для Azure означають назви розгортань. `EmbeddingDimensions` має відповідати моделі та колекції. Після зміни моделі векторів використайте нову колекцію та переіндексуйте опубліковані уроки. Зміна лише чату не вимагає переіндексації.

Виберіть провайдерів чату й векторів у відповідних секціях за зразком [.env.example](../.env.example). Для збереження ключа Azure OpenAI виконайте `./infrastructure/scripts/configure-local-secrets.ps1 -Name azureOpenAiApiKey`. Збереження ключа не змінює активного провайдера.

### Переклад з локальною моделлю

Для запиту з `lessonId` обробник `POST /api/lexemes/lookup` спершу шукає повний текст картки в опублікованому уроці для заданої мови. Він читає приклади, списки повторення й абетку потрібної локалізації та повертає `source=Lesson`. Для такої картки збережена відповідь AI не використовується. Якщо картки немає, обробник перевіряє словники й лише потім звертається до перекладача.

AI-перекладач передає [JSON Schema до Ollama](https://docs.ollama.com/capabilities/structured-outputs) через сумісний з OpenAI endpoint. Для іншого сервера потрібна підтримка `response_format.type=json_schema`. Мова перекладу керує полем `translation`, а `instructionLocale` визначає мову пояснень. Валідація структури не гарантує точності перекладу.

Якщо провайдер повертає некоректну або обрізану відповідь, API повертає HTTP 502. Для недоступного провайдера передбачено HTTP 503, для вичерпаного часу очікування HTTP 504. Для діагностики зіставте `traceId` і `code` з журналом виконань AI.

Щоб перевірити генерацію, запис у тимчасову SQL-базу та повторне читання, запустіть `LiveProvider_PersistsAndReusesTranslation` з `LANGLAB_LIVE_TRANSLATION_PROVIDER=AI`, `AI__Provider=Ollama`, `AI__Ollama__Endpoint=http://localhost:11434/v1` і `AI__Ollama__Model=langlab-chat`. Для запуску з хоста потрібні Docker, завантажена модель та достатній `AI__Timeout` (за замовчуванням 300 секунд).

### Реіндексація бази знань (RAG)
```powershell
# Авторизуйся як admin@langlab.local і запусти індексацію опублікованих уроків у VectorStore:
POST http://localhost:5080/api/admin/ai/knowledge/reindex
GET  http://localhost:5080/api/admin/ai/knowledge/stats
```

## 6. Локальний аналіз мовлення й перевірка моделей

Для `desktop` образ із моделлю Whisper збирається локально. Параметри `LANGLAB_SPEECH_MODEL`, `LANGLAB_SPEECH_THREADS` і `LANGLAB_SPEECH_MAX_SECONDS` задають модель, кількість потоків і максимальну тривалість запису. З `LANGLAB_SPEECH_ANALYSIS=false` доступна текстова практика. Аудіозапит без розпізнавача повертає 503.

Після перевірки згоди API надсилає запис у приватний контейнер без відкритого порту. Whisper розпізнає його без підказки. eSpeak NG перетворює обидва тексти на фонеми для порівняння. Точність відображає подібність фонем, плавність враховує паузи між словами. Загальна оцінка зменшує точність пропорційно паузам, максимум удвічі. Для одного слова використовується лише точність. Це наближення, яке залежить від розпізнавання і не вимірює артикуляцію окремих звуків. AI отримує текст для порад. API зберігає аудіо до 30 днів або до видалення користувачем.

Щоб порівняти встановлені моделі, задай `LANGLAB_LOCAL_OLLAMA_MODEL` та виконай `dotnet test src/backend/LangLab.Api.Tests --filter FullyQualifiedName~Evaluate_local_translator --logger "console;verbosity=detailed"` для кожної. Тест використовує локальний Ollama, ізольовану SQL і вісім сталих фраз. Успішна структурована відповідь та збіг ключового слова рахуються окремо.
