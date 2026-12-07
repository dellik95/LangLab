# ADR-005: Кешування (HybridCache / Redis) та Інтерсептори (EF Core & Angular)

**Статус:** Прийнято  
**Пов’язані задачі:** `#9`, `#57`, `#58`, `#59`, `#61`, `#67`, `#78`, `#103`, `#119`, `#122`

## 1. Стратегія кешування (`.NET HybridCache` + Redis)

Використовується стандартний **`.NET HybridCache`** (L1 in-memory у процесі API + L2 Redis на staging/production). Він забезпечує вбудований захист від cache stampede (`GetOrCreateAsync`) та інвалідацію за тегами (`RemoveByTagAsync`).

### Конвенція ключів і політики TTL

Формат ключа: `langlab:{module}:{entity}:{scope}`

| Дані | Ключ / Тег | TTL | Інвалідація |
|---|---|---|---|
| Реєстр активних мов (`#103`) | `langlab:content:languages:active` · tag `languages` | 30 хв | Зміна таблиці `Languages` |
| Публічний каталог курсів (`#78`) | `langlab:content:catalog:{lang}:{locale}:{level}` · tag `catalog` | 5 хв | Подія `CoursePublished` / `CourseArchived` |
| Опублікований урок (`#79`) | `langlab:content:lesson:{lessonId}` · tag `lesson:{id}` | 10 хв | Оновлення/архівація уроку чи курсу |
| Швидкий lookup `Lexeme` (`#122`) | `langlab:content:lexeme:{lang}:{norm}` · tag `lexeme:{lang}` | 15 хв | Зміна лексеми адміністратором (`#113`) |
| Права підписки (`#101`) | `langlab:billing:entitlements:{userId}` · tag `entitlements:{userId}` | 5 хв | `SubscriptionChangedIntegrationEvent` |
| Метадані TTS-аудіо (`#119`) | `langlab:content:tts:{sha256}` | 24 год | Незмінні (immutable) |

### Що кешувати ЗАБОРОНЕНО
- Токени доступу, `RefreshSession`, коди активації/скидання пароля.
- Активні змінювані практичні сесії (`ExerciseSession`) і непідтверджені чернетки.
- Підписані посилання на GDPR-експорт та приватні AI-діалоги.

### Клієнтське та HTTP-кешування
- Статичні словники `public/i18n/{uk,en}.json` і медіаресурси віддаються з `Cache-Control: public, max-age=31536000, immutable` (з content-hash у назві).
- Публічні read-ендпоінти каталогу підтримують `ETag` / `304 Not Modified`.

---

## 2. Backend-інтерсептори (EF Core 11 + Application Pipeline)

Усі наскрізні технічні обов’язки винесені в `LangLab.BuildingBlocks.Infrastructure` і підключаються до кожного `DbContext` модуля:

1. **`AuditingSaveChangesInterceptor` (`SaveChangesInterceptor`):**
   - Перехоплює `Added` / `Modified` для `AuditableEntity<TId>`.
   - Автоматично заповнює `CreatedAtUtc`, `CreatedBy`, `UpdatedAtUtc`, `UpdatedBy` через `IClock` (UTC) та `ICurrentUser`.
2. **`SoftDeleteSaveChangesInterceptor` (`SaveChangesInterceptor`):**
   - Для сутностей із `ISoftDeletable` переводить `EntityState.Deleted` → `EntityState.Modified` і виставляє `DeletedAtUtc`, `DeletedBy`.
   - Узгоджений із глобальним `HasQueryFilter(e => e.DeletedAtUtc == null)`.
3. **`DomainEventsAndOutboxInterceptor` (`SaveChangesInterceptor`):**
   - Збирає `DomainEvents` з усіх відстежуваних `Entity<TId>`, викликає внутрішньомодульні `IDomainEventHandler<T>` і записує міжмодульні `IIntegrationEvent` у таблицю `OutboxMessages` **у тій самій транзакції БД** (ADR-003), після чого викликає `ClearDomainEvents()`.
4. **`SlowQueryDbCommandInterceptor` (`DbCommandInterceptor`):**
   - Логує SQL-запити повільніші за поріг (наприклад, `> 300 мс`) із `traceId` і назвою модуля **без значень параметрів (без PII)**.
5. **Application Pipeline Behaviors:**
   - `ValidationBehavior` (FluentValidation → `400 ProblemDetails` за полями);
   - `ObservabilityBehavior` (OpenTelemetry span + структуровані логи з `traceId`);
   - `CachingQueryBehavior` (прозоре кешування для `ICacheableQuery<TResponse>` через `HybridCache`).

---

## 3. Frontend-інтерсептори (Angular 22.3 Functional `HttpInterceptorFn`)

Реєструються в `app.config.ts` через `provideHttpClient(withInterceptors([...]))` у чіткому порядку:

1. **`localeAndAuthInterceptor`:**
   - Додає `Accept-Language: <uiLocale>` (`uk` або `en`) та `Authorization: Bearer <accessToken>` (якщо токен є в пам’яті `SessionStore`; токен не зберігається в `localStorage`).
2. **`idempotencyKeyInterceptor`:**
   - Додає заголовок `Idempotency-Key` (UUID) до чутливих `POST`-запитів (AI-виклики, оплата, створення ресурсів), щоб повторний запит при втраті мережі не створював дублікатів чи подвійного списання квоти.
3. **`refreshTokenInterceptor` (`#67`):**
   - Перехоплює `401 Unauthorized` (крім `/auth/login` і `/auth/refresh`).
   - Об’єднує паралельні `401`-запити в **один** виклик `POST /api/auth/refresh` (через спільний lock/Observable), після чого повторює чергу запитів із новим токеном; при невдачі очищує сесію й перенаправляє на `/auth/login?returnUrl=...`.
4. **`problemDetailsErrorInterceptor` (`#61`):**
   - Нормалізує RFC 7807 `ProblemDetails` (`400` помилки полів, `403`, `409` конфлікт версії, `429` із `Retry-After`, мережевий offline) у єдиний типізований `ApiError` із `traceId` для UI-компонентів.
