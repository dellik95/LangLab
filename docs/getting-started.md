# Швидкий старт та робота із системою (Getting Started)

**Мова / Language:** **Українська** | [English](en/getting-started.md)

Цей посібник описує, як розгорнути **LangLab** локально, застосувати міграції БД, імпортувати навчальний контент, запустити API + SPA та перевірити систему тестами.

---

## 1. Передумови (Prerequisites)

| Інструмент | Рекомендована версія | Призначення |
|---|---|---|
| **.NET SDK** | `11.0.x` (GA) | Бекенд (.NET 11 / C# 15), EF Core міграції, CLI-інструменти та тести |
| **Node.js & npm** | Node `24 LTS` або `26+`, `npm 11.x` | Angular 22.3 SPA, Vitest, Pulumi IaC, Playwright E2E |
| **Docker Desktop** | Актуальна | Локальні контейнери: SQL Server 2022, Redis 7, Mailpit, Piper TTS |
| **Git & GitHub CLI (`gh`)** | Актуальна | Гілки, PR, перегляд GitHub Actions |
| **Azure CLI (`az`)** *(опційно)* | Актуальна | Деплой, міграції на Azure Dev, перегляд Container Apps |

---

## 2. Топологія локального середовища

```mermaid
flowchart LR
    Browser["Браузер (localhost:4200)"]
    NG["Angular Dev Server (:4200)\nproxy.conf.json -> /api, /hubs, /health"]
    API["LangLab.Api (.NET 11 :5080)\nASPNETCORE_ENVIRONMENT=Development"]

    subgraph Docker["Docker Compose (langlab-local)"]
        SQL[("SQL Server 2022\nlocalhost:14333")]
        Redis[("Redis 7\nlocalhost:63799")]
        Mailpit["Mailpit SMTP (:1025)\nWeb UI (:8025)"]
        Piper["Piper Neural TTS\nlocalhost:5055"]
    end

    Browser --> NG
    NG -->|REST + SignalR WS| API
    API --> SQL
    API -.->|опційно L2| Redis
    API -->|Листи верифікації / нагадувань| Mailpit
    API -->|L3 синтез аудіо| Piper
```

---

## 3. Покроковий запуск локально

### Крок 1. Налаштування змінних середовища (`.env`)

Скопіюйте шаблон [`.env.example`](../.env.example) у `.env` у корені репозиторію (файл `.env` у `.gitignore` — ніколи не комітьте секрети):

```powershell
Copy-Item .env.example .env
```

Ключові змінні у `.env`:

| Змінна | Локальне значення за замовчуванням | Опис |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | `Server=localhost,14333;Database=LangLab;...` | Рядок підключення до SQL Server |
| `Jwt__SigningKey` | `LangLab_Local_Development_Signing_Key_...` | Ключ підпису JWT (поза `Development`/`Testing` обов'язково унікальний >= 32 символи) |
| `BootstrapAdmin__Email` | `admin@langlab.local` | Email першого адміністратора (ідемпотентний seed) |
| `BootstrapAdmin__Password` | `Admin_Dev_Pass123!` | Пароль першого адміністратора |
| `PublicApp__BaseUrl` | `http://localhost:4200` | Базовий URL фронтенду для листів, OIDC та CSRF |
| `Speech__Provider` | `OpenAiCompatible` | `OpenAiCompatible` (локальний Piper) або `AzureSpeech` / `Disabled` |
| `Smtp__Host` / `Smtp__Port` | `localhost` / `1025` | Локальний поштовий перехоплювач Mailpit (UI: `http://localhost:8025`) |

> У Docker Compose чат і пошук використовують Ollama. Для запуску API окремо від Docker за замовчуванням налаштовано `AI:Provider=Mock` і `AI:EmbeddingProvider=None`. Параметри провайдерів описані в [налаштуваннях локального стеку](integrations-and-local-stack.md).

### Крок 2. Запуск Docker-інфраструктури

```powershell
docker compose up -d
```

Переконайтеся, що всі 4 контейнери у статусі `healthy`:
- **SQL Server 2022**: `localhost:14333` (`sa` / `LangLab_Dev_Pass123!`)
- **Redis 7**: `localhost:63799`
- **Mailpit Web UI**: `http://localhost:8025` (перегляд усіх вихідних листів)
- **Piper Neural TTS**: `http://localhost:5055`

### Крок 3. Застосування EF Core міграцій та початкового seed

Завантажте `.env` у поточну PowerShell-сесію та запустіть `LangLab.Migrator`:

```powershell
Get-Content .env | ForEach-Object {
  if ($_ -match '^\s*([^#][^=]+)=(.*)$') {
    [Environment]::SetEnvironmentVariable($matches[1].Trim(), $matches[2].Trim(), 'Process')
  }
}

dotnet run --project src/backend/tools/LangLab.Migrator/LangLab.Migrator.csproj
```

`LangLab.Migrator` ідемпотентно виконує:
1. Міграції усіх 4 модулів (`IdentityDbContext`, `ContentDbContext`, `AiDbContext`, `BillingDbContext`).
2. Сидінг ролей (`Student`, `Administrator`, `Editor`, `Reviewer`, `Publisher`, `Support`), мовного реєстру (`es` та ін.), тарифів (`free`, `pro`, `team`), AI-агентів (8 системних агентів) та початкового адміністратора.

### Крок 4. Імпорт навчального контенту (іспанська A1, A2, B1)

```powershell
dotnet run --project src/backend/tools/ContentImporter/LangLab.ContentImporter.csproj -- `
  --source src/backend/tools/ContentImporter/SeedData/spanish `
  --publish
```

Це створює/оновлює та публікує курси з програмами:
- **A1 (`spanish-starter-a1`)** — *«Повна базова програма»* (8 модулів, 39 ілюстрованих уроків, включно з демо-уроком та фінальним іспитом A1).
- **A2 (`spanish-everyday-a2`)** — *«Життя та подорожі»* (8 модулів, 30 ілюстрованих уроків).
- **B1 (`spanish-fluency-b1`)** — *«Кар’єра та вільне спілкування»* (8 модулів, 24 ілюстровані уроки).

### Крок 5. Запуск бекенду (`.NET 11`)

> **Важливо:** Поза середовищами `Development` / `Testing` працює production guard, який забороняє запуск із дефолтним `Jwt:SigningKey`. Тому при запуску через `--no-launch-profile` завжди передавайте `ASPNETCORE_ENVIRONMENT=Development`.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/backend/LangLab.Api/LangLab.Api.csproj --no-launch-profile --urls http://localhost:5080
```

Перевірка працездатності:
- Live probe: `http://localhost:5080/health/live`
- Readiness probe (перевіряє SQL Server): `http://localhost:5080/health/ready`
- OpenAPI JSON (доступний у Development): `http://localhost:5080/openapi/v1.json`

### Крок 6. Запуск фронтенду (`Angular 22.3`)

В окремому терміналі:

```powershell
Set-Location src/frontend/langlab-web
npm ci
npx ng serve --port 4200
```

Відкрийте `http://localhost:4200`. Усі запити до `/api/*`, `/hubs/*` та `/health/*` автоматично проксуються на `http://localhost:5080` через `proxy.conf.json`.

---

## 4. Облікові записи та ролі для локальної розробки

| Роль | Email | Пароль | Доступ |
|---|---|---|---|
| **Administrator** | `admin@langlab.local` | `Admin_Dev_Pass123!` | Повний доступ до `/app`, `/admin`, усіх тарифних можливостей |
| **Student** | Зареєструйте через `/auth/register` | Будь-який (>= 8 симв.) | Лист підтвердження прийде у Mailpit (`http://localhost:8025`) |

---

## 5. Основні команди перевірки та тестування

```powershell
# 1. Release-збірка всього бекенду (warnings = errors)
dotnet build src/backend/LangLab.slnx --configuration Release

# 2. Усі бекенд юніт-, контрактні, API- та архітектурні тести (175 тестів)
dotnet test src/backend/LangLab.slnx --configuration Release --no-build --filter "FullyQualifiedName!~MigrationsIntegrationTests"

# 3. Фронтенд: паритет ключів перекладу UK/EN (1470 ключів)
Set-Location src/frontend/langlab-web
npm run i18n:check

# 4. Фронтенд: Production build (75 lazy chunks)
npm run build

# 5. Фронтенд: усі юніт-тести Vitest (26 файлів, 53 тести)
npx ng test --watch=false

# 6. E2E та WCAG 2.1 AA axe-core аудит (потрібен запущений сервер)
Set-Location ../../tests/e2e
npm ci
npm run test:a11y
```

---

## 6. Типові проблеми (Troubleshooting)

1. **`InvalidOperationException: Jwt:SigningKey must be configured...`**
   - Ви запустили API без `ASPNETCORE_ENVIRONMENT=Development`. Встановіть `$env:ASPNETCORE_ENVIRONMENT = 'Development'` або задайте власний `Jwt__SigningKey` довжиною від 32 символів.
2. **Помилка підключення до SQL Server (`localhost,14333`)**
   - Перевірте `docker compose ps` і дочекайтеся статусу `healthy` у `langlab-sqlserver`.
3. **Не приходять листи підтвердження чи скидання пароля**
   - У локальному режимі всі листи перехоплює Mailpit — відкрийте `http://localhost:8025`.
4. **Немає озвучення слів (TTS)**
   - Переконайтеся, що контейнер `langlab-tts` запущений (`http://localhost:5055/healthz`), а у `.env` виставлено `Speech__Provider=OpenAiCompatible`.
