# Security, Authentication, RBAC, Entitlements & GDPR

**Language / Мова:** [Українська](../security-and-auth.md) | **English**

This document details **LangLab**'s security controls, token lifecycle, perimeter defenses, RBAC/entitlement authorization matrices, and GDPR compliance mechanisms.

---

## 1. Authentication Flow: Access JWT + HttpOnly Refresh Cookie

LangLab uses short-lived in-memory Access JWTs paired with rotating `HttpOnly` Refresh Cookies, Token Family Reuse Detection, and per-request `CredentialsVersion` validation:

```mermaid
sequenceDiagram
    participant Browser as Angular SPA
    participant API as AuthEndpoints (/api/auth/*)
    participant DB as identity.Users & RefreshSessions

    Browser->>API: POST /api/auth/login (email, password)
    API->>DB: Verify password hash + check MFA status
    alt MFA enabled
        API-->>Browser: mfaRequired + mfaChallengeToken
        Browser->>API: POST /api/auth/mfa/verify (TOTP / recovery code)
    end
    API->>DB: Create RefreshSession (FamilyId, SHA-256 hash)
    API-->>Browser: 200 OK: AccessToken (15m, RAM) + Set-Cookie: langlab_refresh_token (HttpOnly, SameSite=Lax, Path=/api/auth)

    Note over Browser,API: AccessToken expires after 15 min
    Browser->>API: GET /api/courses (expired Bearer)
    API-->>Browser: 401 Unauthorized
    Browser->>API: POST /api/auth/refresh (Cookie + Origin CSRF Check)
    API->>DB: Lookup RefreshSession by hash
    alt Token already consumed (Reuse Attack!)
        API->>DB: Revoke entire FamilyId!
        API-->>Browser: 401 Unauthorized + ClearRefreshCookie
    else Valid token
        API->>DB: Rotate (old -> Revoked, new in same FamilyId)
        API-->>Browser: New AccessToken + rotated Cookie
    end
```

### Session Hardening Controls
- **`CredentialsVersion` (`cred_ver` claim):** `JwtBearerEvents.OnTokenValidated` verifies `User.Status == Active` and `User.CredentialsVersion == tokenVersion` so password resets, role changes, or account suspensions immediately invalidate active tokens.
- **Startup Production Guard (`Program.cs`):** refuses to boot outside `Development` / `Testing` if `Jwt:SigningKey` is missing, shorter than 32 characters, or equals `DefaultDevSigningKey`.
- **MFA (TOTP + Recovery Codes):** requires password re-verification (`BeginMfaEnrollmentAsync`) and TOTP confirmation (`ConfirmMfaEnrollmentAsync`). Re-enrolling while MFA is already enabled returns `409 MFA_ALREADY_ENABLED`, preventing silent MFA downgrade.
- **Google OIDC:** OAuth2/OIDC sign-in with `state`/`nonce` tracking in `identity.OidcAuthStates`.

---

## 2. Perimeter & Application Security Controls

| Control | Implementation | Protection |
|---|---|---|
| **CSRF Origin Check** | [`OriginCsrfEndpointFilter.cs`](../../src/backend/LangLab.Api/Http/OriginCsrfEndpointFilter.cs) | Protects cookie endpoints (`/api/auth/refresh`, `/api/auth/logout`): validates exact `scheme + host + port` match against API or `PublicAppOptions.BaseUrl`, returning RFC 7807 `403` with `traceId` |
| **Rate Limiting & ForwardedHeaders** | `RateLimitingExtensions.cs` + `Program.cs` | `public-auth` and `public-demo` IP policies; `ForwardedHeadersOptions` constrained to `ForwardLimit = 1` + private RFC1918/CGNAT proxy networks to prevent `X-Forwarded-For` spoofing |
| **Path Traversal Guard** | [`LocalMediaStorageService.cs`](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Cms/LocalMediaStorageService.cs) | Full-path resolution with mandatory trailing `Path.DirectorySeparatorChar` on `fullRoot` |
| **SSML Injection Guard** | [`SpeechSynthesisService.cs`](../../src/backend/LangLab.Api/Speech/SpeechSynthesisService.cs) | `SecurityElement.Escape()` on speech text, `xmlLang`, and `voice` before Azure Speech SSML generation |
| **Stripe Webhook Replay Guard** | [`PaymentGateways.cs`](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Gateways/PaymentGateways.cs) | Constant-time HMAC-SHA256 verification + 5-minute timestamp tolerance (`<= 300s`) + `BillingWebhookEvents` deduplication |
| **Open Redirect Guard** | [`CreateCheckoutSessionCommandHandler.cs`](../../src/backend/Modules/Billing/LangLab.Billing.Application/Checkout/CreateCheckoutSessionCommandHandler.cs) | Validates `SuccessUrl` / `CancelUrl` against `PublicApp:BaseUrl` origin before calling payment gateway |
| **Sanitized Logging** | [`PrivacyLogSanitizer`](../../src/backend/LangLab.Api/Telemetry/LangLabTelemetry.cs) | Redacts JWTs, `Authorization`, `password`, `secret`, `token`, and `apikey` values across HTTP and exception logs |
| **OpenAPI Exposure** | `Program.cs` | `MapOpenApi()` enabled only in `Development` / `Testing` or via explicit `OpenApi:Enabled=true` |

---

## 3. RBAC Authorization Matrix

| Policy (`AuthorizationPolicies`) | Allowed Roles | Scope |
|---|---|---|
| `AuthenticatedUser` | Any signed-in user | Student cabinet, profile, learning |
| `StudentOrAdmin` | `Student`, `Administrator` | Learner features |
| `AdminConsoleAccess` | `Administrator`, `Editor`, `Reviewer`, `Publisher`, `Support` | Access to `/admin` (`adminConsoleGuard`) |
| `ContentEdit` | `Administrator`, `Editor`, `Publisher` | Create & edit courses/modules/lessons |
| `ContentReview` | `Administrator`, `Reviewer`, `Publisher` | Review editorial submissions & issue reports |
| `ContentPublish` | `Administrator`, `Publisher` | Publish & archive courses |
| `SupportRead` | `Administrator`, `Support` | Read-only user lookup, system health, audit logs |
| `AdminOnly` | `Administrator` | Roles, AI agents, system settings, feature flags, billing refunds |

---

## 4. Plan Entitlements Matrix (`IEntitlementChecker`)

| Entitlement (`EntitlementKeys`) | `free` | `pro` | `ultra` | `team` |
|---|:---:|:---:|:---:|:---:|
| Core courses, lessons, base practice, vocabulary | Yes | Yes | Yes | Yes |
| Unlimited practice & Mistakes Review (`practice.unlimited`) | No | Yes | Yes | Yes |
| Automatic PWA Offline Mode (`mobile.offline`) | No | Yes | Yes | Yes |
| Generate a new AI translation (`ai.translator`) | No | Yes | Yes | Yes |
| AI Tutor & Study Plan (`ai.tutor`) | No | Yes | Yes | Yes |
| AI Exercise Generator (`ai.exercise_generator`) | No | Yes | Yes | Yes |
| AI Roleplay (`ai.roleplay`) | No | Yes | Yes | Yes |
| AI Writing Review (`ai.writing_review`) | No | Yes | Yes | Yes |
| Speaking Coach (`ai.pronunciation`) | No | Yes | Yes | Yes |
| Team & Seat Management (`team.manage`) | No | No | No | Yes |
| Monthly tokens per paid AI agent | 0 | 100,000 | 300,000 | 500,000 for the owner |

> Members retain their own quotas. After the owner loses team management access, the team is read-only until access is restored. Billing delivers versioned plan changes to Identity through its outbox.

---

## 5. GDPR Compliance
1. **Consent Ledger (`UserConsent`):** records accepted Privacy Policy & Terms versions with timestamps on registration.
2. **Data Export (`Type = Export`):** aggregates JSON export sections across all 4 modules via `IDataRetentionHandler`; download requires constant-time `DownloadToken` verification (`CryptographicOperations.FixedTimeEquals`) and expires after TTL.
3. **Account Deletion & Anonymization (`Type = Delete`):** scrubs personal records across all 4 modules (including `ExternalLogins`, MFA credentials/recovery/challenges, `OidcAuthStates`, reminders, push subscriptions, and past export archives), anonymizes `User` and invoice PII while preserving accounting records, and clears the refresh cookie via `AuthEndpoints.ClearRefreshCookie()`.
4. **Analytics Cohort Suppression:** cohorts with fewer than `5` learners are suppressed (`Suppressed = true`, `Count = null`).
