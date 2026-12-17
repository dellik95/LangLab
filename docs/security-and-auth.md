# Безпека, автентифікація, права доступу (RBAC / Entitlements) та GDPR

**Мова / Language:** **Українська** | [English](en/security-and-auth.md)

У цьому документі описано архітектуру безпеки **LangLab**: життєвий цикл токенів, захист від атак, рольову модель, тарифні обмеження та відповідність GDPR.

---

## 1. Автентифікація: Access JWT + HttpOnly Refresh Cookie

LangLab використовує двотокенну модель із захистом від викрадення сесій (Token Family Reuse Detection) та миттєвою інвалідацією через `CredentialsVersion`:

```mermaid
sequenceDiagram
    participant Browser as Angular SPA
    participant API as AuthEndpoints (/api/auth/*)
    participant DB as identity.Users & RefreshSessions

    Browser->>API: POST /api/auth/login (email, password)
    API->>DB: Перевірка пароля (ASP.NET Identity Hasher) + MFA?
    alt MFA увімкнено
        API-->>Browser: mfaRequired + mfaChallengeToken
        Browser->>API: POST /api/auth/mfa/verify (TOTP / recovery code)
    end
    API->>DB: Створення RefreshSession (FamilyId, SHA-256 hash)
    API-->>Browser: 200 OK: AccessToken (15 хв, в RAM) + Set-Cookie: langlab_refresh_token (HttpOnly, SameSite=Lax, Path=/api/auth)

    Note over Browser,API: Через 15 хв AccessToken спливає
    Browser->>API: GET /api/courses (прострочений Bearer)
    API-->>Browser: 401 Unauthorized
    Browser->>API: POST /api/auth/refresh (Cookie + Origin CSRF Check)
    API->>DB: Пошук RefreshSession за хешем
    alt Токен уже використано (Reuse Attack!)
        API->>DB: Відкликання всієї FamilyId!
        API-->>Browser: 401 Unauthorized + ClearRefreshCookie
    else Валідний токен
        API->>DB: Ротація (старий -> Revoked, новий у тій же FamilyId)
        API-->>Browser: Новий AccessToken + нова Cookie
    end
```

### Ключові механізми контролю сесій
- **`CredentialsVersion` (`cred_ver` claim):** при кожному запиті `JwtBearerEvents.OnTokenValidated` перевіряє, що `User.Status == Active` і `User.CredentialsVersion == tokenVersion`. Зміна пароля, блокування чи підвищення прав негайно робить усі старі Access JWT недійсними.
- **Production Guard (`Program.cs`):** поза середовищами `Development` і `Testing` сервер відмовляється стартувати, якщо `Jwt:SigningKey` відсутній, коротший за 32 символи або дорівнює `DefaultDevSigningKey`.
- **MFA (TOTP + Recovery Codes):**
  - Увімкнення потребує повторної перевірки пароля (`BeginMfaEnrollmentAsync`) та підтвердження TOTP-коду (`ConfirmMfaEnrollmentAsync`).
  - Якщо MFA вже активний, повторний enroll відхиляється (`409 MFA_ALREADY_ENABLED`) — неможливо мовчки вимкнути MFA до підтвердження нового секрету.
- **Google OIDC:** підтримка входу/реєстрації через Google OAuth2/OIDC з перевіркою `state`/`nonce` (`identity.OidcAuthStates`).

---

## 2. Захист периметру та веб-безпека

| Механізм | Реалізація | Що захищає |
|---|---|---|
| **CSRF Origin Check** | [`OriginCsrfEndpointFilter.cs`](../src/backend/LangLab.Api/Http/OriginCsrfEndpointFilter.cs) | Захищає cookie-ендпоінти (`/api/auth/refresh`, `/api/auth/logout`): перевіряє повний збіг `scheme + host + port` із API або `PublicAppOptions.BaseUrl`, повертає RFC 7807 `403` із `traceId` |
| **Rate Limiting & ForwardedHeaders** | `RateLimitingExtensions.cs` + `Program.cs` | Політики `public-auth` і `public-demo` по IP клієнта; `ForwardedHeadersOptions` обмежені `ForwardLimit = 1` та приватними підмережами проксі (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`, `100.64.0.0/10`) для захисту від підробки `X-Forwarded-For` |
| **Path Traversal Guard** | [`LocalMediaStorageService.cs`](../src/backend/Modules/Content/LangLab.Content.Infrastructure/Cms/LocalMediaStorageService.cs) | Нормалізація шляху + обов’язковий trailing `Path.DirectorySeparatorChar` на `fullRoot` проти префіксного обходу (`../media-other/`) |
| **SSML Injection Guard** | [`SpeechSynthesisService.cs`](../src/backend/LangLab.Api/Speech/SpeechSynthesisService.cs) | `SecurityElement.Escape()` для тексту, `xmlLang` та `voice` перед формуванням Azure Speech SSML |
| **Stripe Webhook Replay Protection** | [`PaymentGateways.cs`](../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Gateways/PaymentGateways.cs) | Constant-time HMAC-SHA256 перевірка підпису + перевірка 5-хвилинного вікна timestamp (`<= 300s`) + дедуплікація `BillingWebhookEvents` |
| **Open Redirect Guard** | [`CreateCheckoutSessionCommandHandler.cs`](../src/backend/Modules/Billing/LangLab.Billing.Application/Checkout/CreateCheckoutSessionCommandHandler.cs) | Перевірка `SuccessUrl` / `CancelUrl` на same-origin із `PublicApp:BaseUrl` перед передачею у платіжний шлюз |
| **Sanitized Logging** | [`PrivacyLogSanitizer`](../src/backend/LangLab.Api/Telemetry/LangLabTelemetry.cs) | Редакція JWT, `Authorization`, `password`, `secret`, `token`, `apikey` у логах middleware та `GlobalExceptionHandler` |
| **OpenAPI Exposure** | `Program.cs` | `MapOpenApi()` доступний лише у `Development` / `Testing` або за явним `OpenApi:Enabled=true` |

---

## 3. Рольова модель доступу (RBAC та Scoped Roles)

| Політика (`AuthorizationPolicies`) | Дозволені ролі | Призначення |
|---|---|---|
| `AuthenticatedUser` | Будь-який авторизований користувач | Особистий кабінет, навчання, профіль |
| `StudentOrAdmin` | `Student`, `Administrator` | Навчальні функції студента |
| `AdminConsoleAccess` | `Administrator`, `Editor`, `Reviewer`, `Publisher`, `Support` | Вхід у `/admin` (`adminConsoleGuard`) |
| `ContentEdit` | `Administrator`, `Editor`, `Publisher` | Створення та редагування курсів/модулів/уроків |
| `ContentReview` | `Administrator`, `Reviewer`, `Publisher` | Рецензування контенту та тікетів |
| `ContentPublish` | `Administrator`, `Publisher` | Публікація та архівація курсів |
| `SupportRead` | `Administrator`, `Support` | Перегляд користувачів, здоров’я системи, аудит-логів |
| `AdminOnly` | `Administrator` | Керування ролями, AI-агентами, налаштуваннями, feature flags, рефандами |

> Додатково `ScopedAuthorizationService` підтримує обмеження прав персоналу конкретною мовою або курсом (`RoleAssignment` зі скоупом).

---

## 4. Матриця тарифів та Entitlements (`IEntitlementChecker`)

Доступ до платних функцій перевіряється **на сервері** через `.RequireEntitlement(EntitlementKeys.*)` і **на клієнті** через `entitlementGuard(...)` та `SessionStore.hasEntitlement(...)`:

| Можливість (`EntitlementKeys`) | `free` | `pro` | `ultra` | `team` |
|---|:---:|:---:|:---:|:---:|
| Базові курси, уроки, базові вправи, словник | Так | Так | Так | Так |
| Безлімітна практика та «Робота над помилками» (`practice.unlimited`) | Ні | Так | Так | Так |
| Автоматичний офлайн-режим PWA (`mobile.offline`) | Ні | Так | Так | Так |
| Генерація перекладу через AI (`ai.translator`) | Ні | Так | Так | Так |
| AI-тьютор і навчальний план (`ai.tutor`) | Ні | Так | Так | Так |
| Генератор вправ (`ai.exercise_generator`) | Ні | Так | Так | Так |
| Рольові діалоги (`ai.roleplay`) | Ні | Так | Так | Так |
| Перевірка письма (`ai.writing_review`) | Ні | Так | Так | Так |
| Speaking Coach (`ai.pronunciation`) | Ні | Так | Так | Так |
| Керування командами та ліцензіями (`team.manage`) | Ні | Ні | Ні | Так |
| Токени на платного AI-агента за місяць | 0 | 100 000 | 300 000 | 500 000 власнику |

> Учасники зберігають власні квоти. Після втрати власником права керування команда доступна для читання до поновлення доступу. Billing передає версії тарифу в Identity через Outbox.

---

## 5. Відповідність GDPR (Приватність даних)

1. **Реєстрація згод (`UserConsent`):** під час реєстрації фіксуються версії політики приватності й умов використання з точним часом прийняття.
2. **Експорт даних (`POST /api/me/data-requests` із `Type = Export`):**
   - `PrivacyDataRequestService` агрегує секції експорту з усіх 4 модулів через `IEnumerable<IDataRetentionHandler>`.
   - Завантаження (`GET /api/me/data-requests/{id}/download?token=...`) вимагає обов’язкової constant-time перевірки `DownloadToken` (`CryptographicOperations.FixedTimeEquals`) і має обмежений TTL.
3. **Видалення / анонімізація акаунта (`Type = Delete`):**
   - Очищає всі персональні дані по всіх 4 модулях (включно з `RefreshSessions`, `SecurityTokens`, `ExternalLogins`, MFA-таблицями, `OidcAuthStates`, нагадуваннями та попередніми архівами експорту), анонімізує `User` та бухгалтерські реквізити рахунків зі збереженням фінансового обліку, і викликає `AuthEndpoints.ClearRefreshCookie(httpContext)`.
4. **Аналітична приватність:** у `AdminAnalyticsService` когорти чисельністю менше `5` користувачів автоматично придушуються (`Suppressed = true`, `Count = null`).
