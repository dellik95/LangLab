# Швидкий старт та робота із системою (Getting Started)

**Мова / Language:** **Українська** | [English](en/getting-started.md)

Цей посібник описує, як розгорнути **LangLab** локально, застосувати міграції БД, імпортувати навчальний контент, запустити API + SPA та перевірити систему тестами.

---

## 1. Передумови (Prerequisites)

| Інструмент | Рекомендована версія | Призначення |
|---|---|---|
| **.NET SDK** | `11.0.x` (GA) | Бекенд (.NET 11 / C# 15), EF Core міграції, CLI-інструменти та тести |
| **Node.js & npm** | Node `24 LTS` або `26+`, `npm 11.x` | Angular 22.3 SPA, Vitest, Playwright E2E |
| **Pulumi CLI / PowerShell** | 3.x / 7.4+ | Локальний деплой та CI |
| **Docker Desktop** | Актуальна | Локальні контейнери: SQL Server 2022, Redis 7, Mailpit, Piper TTS |
| **Git & GitHub CLI (`gh`)** | Актуальна | Гілки, PR, перегляд GitHub Actions |
| **Azure CLI (`az`)** *(опційно)* | Актуальна | Деплой, міграції на Azure Dev, перегляд Container Apps |

---

## 2. Топологія локального середовища

```mermaid
flowchart LR
    Browser["localhost:5080"]
    subgraph Docker["Pulumi (langlab-desktop)"]
        API["LangLab.Api + Angular SPA"]
        AI["Ollama (:11434)"]
        Blobs["Azurite (:10000)"]
        SQL[("SQL Server 2022\nlocalhost:14333")]
        Redis[("Redis 7\nlocalhost:63799")]
        Mailpit["Mailpit SMTP (:1025)\nWeb UI (:8025)"]
        Piper["Piper Neural TTS\nlocalhost:5055"]
    end

    Browser --> API
    API --> AI
    API --> Blobs
    API --> SQL
    API --> Redis
    API -->|Листи верифікації / нагадувань| Mailpit
    API -->|L3 синтез аудіо| Piper
```

---

## 3. Покроковий запуск локально

### Крок 1. Налаштування змінних середовища (`.env`)

Скопіюйте шаблон [`.env.example`](../.env.example) у `.env` у корені репозиторію (файл `.env` у `.gitignore` — ніколи не комітьте секрети):

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
```

Під час першого запуску `-Initialize` запитає чотири [секрети Pulumi](../infrastructure/local/README.md#desktop-secrets). У `.env` зберігайте лише відкриті налаштування.

| Налаштування | Джерело або типове значення | Опис |
|---|---|---|
| `sqlSaPassword` | Pulumi Config | SQL Server |
| `jwtSigningKey` | Pulumi Config | Ключ підпису JWT |
| `ttsApiKey` | Pulumi Config | Ключ локального Piper |
| `BootstrapAdmin__Email` | `.env` | Email першого адміністратора (ідемпотентний seed) |
| `bootstrapAdminPassword` | Pulumi Config | Пароль першого адміністратора |
| `PublicApp__BaseUrl` | `http://localhost:5080` у Docker, `http://localhost:4200` для окремого фронтенду | Базовий URL для листів, OIDC та CSRF |
| `Speech__Provider` | `OpenAiCompatible` | `OpenAiCompatible` (локальний Piper) або `AzureSpeech` / `Disabled` |
| `Smtp__Host` / `Smtp__Port` | `localhost` / `1025` | Локальний поштовий перехоплювач Mailpit (UI: `http://localhost:8025`) |

> У Pulumi чат і пошук використовують Ollama. Для запуску API окремо від Docker за замовчуванням налаштовано `AI:Provider=Mock` і `AI:EmbeddingProvider=None`. Параметри провайдерів описані в [налаштуваннях локального стеку](integrations-and-local-stack.md).

### Крок 2. Запуск через Pulumi

Команди нижче призначені для нової БД. Для наявних даних спочатку виконайте [інструкцію підключення томів](../infrastructure/local/README.md).

```powershell
./infrastructure/local/up.ps1 -Initialize -Preview -ImportContent
./infrastructure/local/up.ps1 -ImportContent
Invoke-RestMethod http://localhost:5080/health/ready
```

Pulumi виконує міграції перед запуском [LangLab](http://localhost:5080). Для звичайних оновлень використовуйте `./infrastructure/local/up.ps1`. Додавайте `-ImportContent` лише для публікації курсів.

## 4. Облікові записи та ролі для локальної розробки

| Роль | Email | Пароль | Доступ |
|---|---|---|---|
| **Administrator** | `BootstrapAdmin__Email` | `bootstrapAdminPassword` (Pulumi) | Повний доступ до `/app`, `/admin`, усіх тарифних можливостей |
| **Student** | Зареєструйте через `/auth/register` | Будь-який (>= 8 симв.) | Лист підтвердження прийде у Mailpit (`http://localhost:8025`) |

---

## 5. Основні команди перевірки та тестування

Запустіть [локальні перевірки CI](../infrastructure/ci/README.md).

```powershell
pwsh -File infrastructure/ci/run.ps1
```

## 6. Типові проблеми (Troubleshooting)

1. **`InvalidOperationException: Jwt:SigningKey must be configured...`**
   - Ви запустили API без `ASPNETCORE_ENVIRONMENT=Development`. Встановіть `$env:ASPNETCORE_ENVIRONMENT = 'Development'` або задайте власний `Jwt__SigningKey` довжиною від 32 символів.
2. **Помилка підключення до SQL Server (`localhost,14333`)**
   - Перевірте `docker ps --filter name=langlab-desktop-` і дочекайтеся статусу `healthy` у `langlab-desktop-sqlserver`.
3. **Не приходять листи підтвердження чи скидання пароля**
   - У локальному режимі всі листи перехоплює Mailpit — відкрийте `http://localhost:8025`.
4. **Немає озвучення слів (TTS)**
   - Переконайтеся, що контейнер `langlab-desktop-tts` запущений (`http://localhost:5055/healthz`), а у `.env` виставлено `Speech__Provider=OpenAiCompatible`.
