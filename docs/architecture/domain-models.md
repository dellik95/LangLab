# Опис доменних і реляційних моделей даних LangLab

**СУБД:** SQL Server · **ORM:** EF Core 11 · **Підхід:** **DDD + Clean Architecture** (агрегати, Value Objects, багаті доменні моделі).

## Базові класи та інкапсуляція спільних полів (`BuildingBlocks.Domain`)

Жодна сутність не дублює службові поля вручну — вони інкапсульовані в базових класах і заповнюються автоматично через `AuditingAndOutboxInterceptor` у `SaveChangesAsync`:

```csharp
public abstract class Entity<TId> where TId : notnull
{
    public TId Id { get; protected init; } = default!;
    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();
    protected void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
    public void ClearDomainEvents() => _domainEvents.Clear();
}

public abstract class AuditableEntity<TId> : Entity<TId> where TId : notnull
{
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public Guid? UpdatedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
}

public abstract class AuditableAggregateRoot<TId> : AuditableEntity<TId> where TId : notnull;
public interface ISoftDeletable { DateTimeOffset? DeletedAtUtc { get; } Guid? DeletedBy { get; } }
public interface ILanguageScoped { LanguageCode TargetLanguage { get; } }
```

- **Ключі:** `Guid` (UUIDv7 через `Guid.CreateVersion7()`) для оптимального кластерного індексу.
- **У таблицях нижче** поля `AuditableEntity` (`CreatedAtUtc`, `CreatedBy`, `UpdatedAtUtc`, `UpdatedBy`, `RowVersion`) успадковуються автоматично й опускаються для стислості, а **Aggregate Roots** позначено жирним.

## Загальна ER-діаграма

```mermaid
erDiagram
    User ||--o{ UserRole : has
    User ||--o{ RefreshSession : has
    User ||--|| UserProfile : owns
    User ||--o{ UserLanguageProfile : learns
    User ||--o{ UserConsent : accepts

    Language ||--o{ Course : categorizes
    Language ||--o{ Lexeme : defines
    Course ||--o{ Module : contains
    Module ||--o{ Lesson : contains
    Lesson ||--o{ LessonLexeme : links
    Lexeme ||--o{ LexemeTranslation : translates

    User ||--o{ Enrollment : enrolls
    User ||--o{ LessonProgress : tracks
    User ||--o{ ExerciseSession : practices
    User ||--o{ UserWord : saves
    User ||--o{ UserLanguageXp : earns
    User ||--o{ UserMistake : reviews

    User ||--o{ AiConversation : chats
    User ||--o{ TranslationEntry : translates
    User ||--o{ Subscription : subscribes
```

*(Пов’язаність між модулями логічна — за `Guid`, без зовнішніх ключів між різними SQL-схемами, згідно з ADR-002.)*

---

## 1. Модуль `Identity` (схема `identity`)

| Сутність / Таблиця | Ключові поля | Індекси й правила |
|---|---|---|
| `Users` | `Id (PK)`, `Email`, `NormalizedEmail`, `PasswordHash`, `EmailConfirmedAtUtc`, `Status (Pending/Active/Blocked)`, `CredentialsVersion`, `CreatedAtUtc`, `RowVersion` | `UNIQUE(NormalizedEmail)`; блокування інкрементує `CredentialsVersion` |
| `Roles` & `RoleAssignments` | `Role(Id, Code, Name)`, `RoleAssignment(Id, UserId, RoleId, ScopeType [Global/Language/Course], ScopeId)` | Підтримка scoped-ролей (`#118`): напр. `Reviewer` для `es` |
| `RefreshSessions` | `Id (PK)`, `UserId (FK)`, `FamilyId`, `TokenHash`, `ExpiresAtUtc`, `RevokedAtUtc`, `ReplacedBySessionId`, `DeviceInfo` | `INDEX(UserId, RevokedAtUtc)`, `UNIQUE(TokenHash)`; повторне використання відкликає всю `FamilyId` |
| `SecurityTokens` | `Id (PK)`, `UserId (FK)`, `Purpose (VerifyEmail/ResetPassword)`, `TokenHash`, `ExpiresAtUtc`, `ConsumedAtUtc` | Одноразове використання з перевіркою `Purpose` |
| `UserProfiles` | `UserId (PK/FK)`, `DisplayName`, `UiLocale (uk/en)`, `NativeLanguage`, `Timezone`, `Theme (Light/Dark/System)`, `ActiveTargetLanguage`, `RowVersion` | Глобальні налаштування користувача |
| `UserLanguageProfiles` | `Id (PK)`, `UserId (FK)`, `TargetLanguage`, `LevelScale`, `LevelCode`, `DailyMinutes (5..30)`, `OnboardingStep`, `CompletedAtUtc`, `GoalsJson`, `InterestsJson`, `RowVersion` | `UNIQUE(UserId, TargetLanguage)` (`#104`) |
| `UserConsents` | `Id (PK)`, `UserId (FK)`, `DocumentType (Privacy/Terms/Marketing/Voice)`, `DocumentVersion`, `AcceptedAtUtc`, `RevokedAtUtc`, `IpHash` | Версійний аудит згод GDPR (`#109`) |
| `AuditEntries` | `Id (PK)`, `ActorId`, `TargetId`, `Action`, `OldValueJson`, `NewValueJson`, `TraceId`, `CreatedAtUtc` | Фіксує зміни ролей, блокування та перегляд ПД підтримкою (`#46`) |
| `OutboxMessages` | `Id (PK)`, `Type`, `PayloadJson`, `OccurredAtUtc`, `ProcessedAtUtc`, `RetryCount`, `DedupeKey` | Transactional Outbox для Hangfire (ADR-003) |

---

## 2. Модуль `Content` (схема `content`)

| Сутність / Таблиця | Ключові поля | Індекси й правила |
|---|---|---|
| `Languages` | `Code (PK, BCP-47)`, `DefaultVariant`, `IsEnabled`, `LevelScale`, `WritingDirection`, `AccentColor`, `SpecialCharsJson`, `TtsVoice`, `SttLocale`, `NormalizationProfile` | Реєстр мов (`#103`); на старті `es` активна, далі `en` |
| `Courses` | `Id (PK)`, `Slug`, `TargetLanguage (FK)`, `InstructionLocale`, `LevelScale`, `LevelCode`, `Title`, `Summary`, `CoverAssetId`, `Status (Draft/Published/Archived)`, `Version` | `UNIQUE(Slug)`; публічна видача вимагає `Status = Published` |
| `Modules` | `Id (PK)`, `CourseId (FK)`, `Title`, `Position`, `Version` | `UNIQUE(CourseId, Position)` у межах транзакції |
| `Lessons` | `Id (PK)`, `ModuleId (FK)`, `Slug`, `Title`, `Summary`, `TheoryText`, `ExamplesText`, `BlocksJson (M3)`, `Position`, `Status`, `SourceKey`, `Version` | `UNIQUE(ModuleId, Slug)`; `SourceKey` для ідемпотентного імпорту `#20` |
| `Lexemes` | `Id (PK)`, `TargetLanguage (FK)`, `Lemma`, `NormalizedLemma`, `PartOfSpeech`, `GrammarAttributesJson`, `AudioAssetId` | `UNIQUE(TargetLanguage, NormalizedLemma, PartOfSpeech)` (`#113`) |
| `LexemeTranslations` | `Id (PK)`, `LexemeId (FK)`, `InstructionLocale`, `Translation`, `Notes` | `UNIQUE(LexemeId, InstructionLocale)` |
| `LessonLexemes` | `LessonId (FK)`, `LexemeId (FK)`, `Position`, `ContextExample` | `PK(LessonId, LexemeId)` |
| `GrammarTopics` & `GrammarExamples` | `GrammarTopic(Id, TargetLanguage, InstructionLocale, Category, Title, Formula, BodyJson)`, `GrammarExample(Id, TopicId, Text, Translation, Position)` | Без колонок із назвою конкретної мови (R2) |
| `MediaAssets` | `Id (PK)`, `StorageKey`, `MimeType`, `SizeBytes`, `AltText`, `Language`, `TranscriptText`, `Sha256` | Дедуплікація аудіо TTS та медіа (`#84`, `#119`) |

---

## 3. Модуль `Learning` (схема `learning`)

| Сутність / Таблиця | Ключові поля | Індекси й правила |
|---|---|---|
| `Enrollments` | `Id (PK)`, `UserId`, `CourseId`, `TargetLanguage`, `EnrolledAtUtc`, `LastLessonId` | `UNIQUE(UserId, CourseId)` |
| `LessonProgresses` | `Id (PK)`, `UserId`, `LessonId`, `TargetLanguage`, `Status (InProgress/Completed)`, `ActiveSeconds`, `CompletedAtUtc` | `UNIQUE(UserId, LessonId)`; інтервали простою > 5 хв не додаються |
| `Exercises` | `Id (PK)`, `LessonId`, `TargetLanguage`, `InstructionLocale`, `LevelScale`, `LevelCode`, `Type`, `Direction`, `AccentPolicy`, `PayloadJson`, `Version` | Версіоновані типізовані завдання (`#22`) |
| `ExerciseSessions` & `ExerciseAttempts` | `Session(Id, UserId, LessonId, TargetLanguage, Status [Active/Completed/Abandoned], Score, ExpiresAtUtc)`, `Attempt(Id, SessionId, ExerciseId, ExerciseVersion, AnswerJson, Score, AccentWarning, HintUsed)` | Сесія живе 7 днів, фіксує версію вправ (`#24`) |
| `UserWords` & `UserWordReviewStates` | `UserWord(Id, UserId, LexemeId, TargetLanguage, InstructionLocale, ContextSentence, IsFavorite)`, `ReviewState(UserWordId PK, Stability, Difficulty, ElapsedDays, ScheduledDays, Reps, Lapses, NextReviewAtUtc)` | Алгоритм **FSRS-5** (`#35`); ліміт 10 000 слів на користувача |
| `UserLanguageXps` & `XpTransactions` | `UserLanguageXp(UserId, TargetLanguage, TotalXp, CurrentStreak, LongestStreak, StreakFreezesAvailable, LastActivityLocalDate)`, `XpTransaction(Id, UserId, TargetLanguage, Amount, Reason, DedupeKey, CreatedAtUtc)` | `PK(UserId, TargetLanguage)` — **повністю окремо для кожної мови** (`#32`) |
| `UserMistakes` | `Id (PK)`, `UserId`, `TargetLanguage`, `SourceType`, `SourceId`, `WrongCount`, `ConsecutiveCorrect`, `LastMistakeAtUtc`, `MasteredAtUtc` | Черга для «Роботи над помилками» (`#123`); закривається після 2 правильних повторень |

---

## 4. Модуль `Ai` (схема `ai`)

| Сутність / Таблиця | Ключові поля | Індекси й правила |
|---|---|---|
| `AgentVersions` | `Id (PK)`, `AgentKey`, `Version`, `Provider`, `Model`, `PromptTemplate`, `LanguageOverridesJson`, `Status (Draft/Published/Archived)` | Єдина канонічна модель для `#38`, `#97`, `#98` |
| `AiExecutionLogs` | `Id (PK)`, `RequestId`, `UserId`, `AgentKey`, `TargetLanguage`, `InstructionLocale`, `InputTokens`, `OutputTokens`, `CostEur`, `LatencyMs`, `Status`, `TraceId`, `CreatedAtUtc` | `UNIQUE(RequestId)` для ідемпотентності списання квот |
| `AiConversations` & `AiMessages` | `Conversation(Id, UserId, TargetLanguage, InstructionLocale, Mode, ScenarioId, MissionStateJson, CreatedAtUtc)`, `Message(Id, ConversationId, Role, Content, CreatedAtUtc)` | Очищення через 180 днів (`#117`) або за запитом користувача |
| `TranslationEntries` | `Id (PK)`, `UserId`, `SourceLanguage`, `TargetLanguage`, `SourceText`, `TranslatedText`, `ExplanationJson`, `CreatedAtUtc` | Очищення через 180 днів (`#117`) |
| `Scenarios` | `Id (PK)`, `TargetLanguage`, `LevelCode`, `Title`, `UserRole`, `AiRole`, `GoalsJson (3 цілі)` | Єдина сутність для рольових місій (`#88`) |

---

## 5. Модуль `Billing` (схема `billing`, M3)

| Сутність / Таблиця | Ключові поля | Індекси й правила |
|---|---|---|
| `Plans` | `Id (PK)`, `Code (Free/Premium/Team)`, `PriceMonthlyEur`, `PriceAnnualEur`, `FeaturesJson` | Ціни для ЄС із ПДВ |
| `Subscriptions` | `Id (PK)`, `UserId`, `PlanId`, `Status`, `ProviderSubscriptionId`, `CurrentPeriodEndUtc` | `Entitlement` покриває **всі цільові мови** |
| `Invoices` | `Id (PK)`, `UserId`, `SequentialNumber`, `NetAmountEur`, `VatRate`, `VatAmountEur`, `TotalEur`, `Status`, `IssuedAtUtc` | Зберігаються анонімізовано за податковими вимогами після видалення акаунта (`#96`, `#120`) |
