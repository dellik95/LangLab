# LangLab · аудит дефектів і план виправлення меж бекенду

**14 грудня 2026 · база `6c8422d` з локальними змінами · 36 карток · 22 з локальним відтворенням**

[Висновок](#summary) · [Реєстр дефектів](#issues) · [Межі відповідальності](#map) · [Докази](#detail) · [Як перевірено](#method) · [Перевірки відтворення](#tests) · [Черга змін](#rollout) · [Усі розділи Application](#slices) · [Залежності](#refs)

[Стан реалізації 36 карток, результати тестів і порядок міграцій](#implementation)

<a id="summary"></a>
## Висновок

**Зберегти модульний моноліт. Спершу виправити операції, які залишають суперечливі факти після повтору, паралельного запису або часткового збою.** Перша хвиля охоплює повернення коштів, вибір підписки, доставку права доступу і видалення даних. Другу хвилю можна вести паралельно для прогресу, видимості матеріалів та резервування AI. Перенесення папок на цьому етапі ускладнить перевірку результатів.

| Спостереження в ізольованому SQL Server LocalDB | Яку межу треба виправити |
|---|---|
| Для невідомого платежу надійшло повідомлення про повернення 1 одиниці. Система створила кредит-ноту на −999 за іншою транзакцією. Повтор з іншим id події зачепив ще один рахунок. | [PAY01](#pay01) · підтвердження повернення слід зіставляти з конкретною транзакцією. |
| Після помилки передачі тарифу та повтору події залишилися активна підписка, один рахунок і оброблений webhook. Повторного виклику отримувача немає. | [PAY02](#pay02) · Billing фіксує факт оплати, окремий власник доступу приймає його надійно. |
| Після двох викликів видалення в Content власник команди продовжує бачити email учасника у звіті. | [DEL01](#del01) · запит на видалення повинен включати дані команд і похідні проєкції. |
| За два одночасно завершені уроки журнал зафіксував 40 XP. У зведенні залишилося 20 XP й один урок. | [LRN01](#lrn01) · журнал винагород і підсумок мають єдине правило конкурентного запису. |
| Повтор того самого завершення залишив 60 секунд в активності й 120 секунд у прогресі уроку. | [LRN02](#lrn02) · рішення про повтор має передувати будь-якому накопиченню. |
| Урок з модуля Draft відхилено плеєром. Він потрапив до manifest та джерела індексу як Published і Public. | [PUB01](#pub01) · спільну політику релізу матеріалів має визначати видавець контенту. |
| Два резерви по 0,75 за ліміту 1,00 дозволили записати 1,50. Другий commit першого резерву збільшив суму до 2,25. | [AI01](#ai01) і [AI02](#ai02) · облік бюджетів має власні стани й інваріанти. |

Цей документ доповнює [попередній план рефакторингу](backend-refactoring-plan.md) та перевіряє припущення [плану меж модулів](module-boundaries-plan.md). Попередній реєстр корисний для навігації по файлах. Для кожного порушеного правила вказано, як перевірити його виконання після виправлення. Попередні B1, B2, C1, C3 та A1 мають нові результати відтворення. Поведінку з реальними провайдерами з цих дослідів виводити не можна.

<a id="issues"></a>
## Пріоритети та докази

**P0** — першочергове обмеження шкоди для грошей, прав або даних після видалення. **P1** — дефект стану, витрат, публікації чи виконання, який варто закрити до розширення відповідної функції. **P2** — суттєва прогалина контракту, діагностики або незатверджена політика. Пріоритет — рекомендація за наслідком. Частоту в продакшені не виміряно.

**SQL** означає відтворення на мігрованій тестовій БД у вказаній точці входу. **Код** означає однозначну поведінку реалізації, перевірену читанням. **Ризик** означає правдоподібний збій з невиконаною умовою. **Питання** означає, що бракує продуктового рішення. Позначка охоплює спостереження, запропонований власник є архітектурною рекомендацією.

**5 P0 · 24 P1 · 7 P2.** За видом доказів — 22 SQL, 5 за кодом, 7 ризиків і 2 питання щодо вимог. Картка може охоплювати кілька пов’язаних симптомів одного рішення.

| Картка | Пріоритет | Доказ | Проблема |
| --- | --- | --- | --- |
| [PAY01](#pay01) | P0 | SQL | Повернення може змінити сторонній рахунок на повну суму |
| [PAY02](#pay02) | P0 | SQL | Оплата збережена, повтор події не відновлює тариф |
| [PAY03](#pay03) | P0 | SQL | Скасування старої угоди обнуляє чинний план |
| [PAY04](#pay04) | P0 | SQL | Невідомий зовнішній ідентифікатор і запізніла подія змінюють іншу підписку |
| [DEL01](#del01) | P0 | SQL | Після підтвердження видалення в Content команда досі бачить email учасника |
| [PAY05](#pay05) | P1 | SQL | Незавершене оформлення замовлення приховує чинну підписку |
| [PAY06](#pay06) | P1 | Код | Успіх локальної команди не підтверджує виконання у провайдера |
| [PAY07](#pay07) | P1 | SQL | Два незалежні кеші бачать різні права після зміни плану |
| [LRN01](#lrn01) | P1 | SQL | Конкурентні завершення гублять XP, час і кількість уроків |
| [LRN02](#lrn02) | P1 | SQL | Повтор завершення вдруге збільшує тривалість уроку |
| [LRN03](#lrn03) | P1 | SQL | Онлайн, офлайн і прямий complete мають різні наслідки |
| [LRN04](#lrn04) | P1 | SQL | Запізнілий reset може скасувати новіше завершення |
| [LRN05](#lrn05) | P1 | SQL | Синхронізація підтверджує дії, зміст яких не виконано |
| [LRN06](#lrn06) | P1 | Ризик | Спроба або рейтинг картки можуть зберегтися без зміни журналу помилок |
| [PUB01](#pub01) | P1 | SQL | Плеєр, пакет і пошукове джерело по-різному трактують чернетку модуля |
| [PUB02](#pub02) | P1 | SQL | Різні пакети мають однакові версію та контрольну суму |
| [PUB03](#pub03) | P1 | Ризик | Фізично видалений урок може залишитися в RAG |
| [PUB04](#pub04) | P1 | SQL | Видалення авторського уроку стирає позицію учня, але залишає XP |
| [DEL02](#del02) | P1 | SQL | Завершення очищення AI не прибирає зв’язок користувача з workflow |
| [PRO01](#pro01) | P1 | SQL | Звичайне читання профілю створює запис для невідомої мови |
| [TEAM01](#team01) | P1 | SQL | У звіті команди поєднуються уроки з різних мов |
| [AI01](#ai01) | P1 | SQL | Кілька незавершених операцій витрачають одну залишкову суму |
| [AI02](#ai02) | P1 | SQL | Повторний commit резерву повторно списує гроші й токени |
| [AI03](#ai03) | P1 | SQL | Повтор після Failed завершується SQL-конфліктом |
| [AI04](#ai04) | P1 | SQL | Кеш відповіді може належати іншому агентові |
| [AI05](#ai05) | P1 | Ризик | Відмова між генерацією і створенням практики залишає сесію без зв’язку |
| [AI06](#ai06) | P1 | Ризик | Генератор створює нове завдання з уже зайнятим ключем |
| [OPS01](#ops01) | P1 | Код | Команда повтору позначає роботу успішною без запуску виконавця |
| [OPS03](#ops03) | P1 | Ризик | Нагадування та листи можуть бути доставлені повторно |
| [PAY08](#pay08) | P2 | Питання | Перелік функцій плану, пільговий період і фактичний доступ |
| [PUB05](#pub05) | P2 | Ризик | Після зміни перекладу в кеші каталогу залишаються старі дані |
| [DEL03](#del03) | P2 | Питання | Перелік даних експорту та перелік об’єктів видалення розвиваються окремо |
| [TEAM02](#team02) | P2 | Код | Успіх призначення залежить від повного поточного дерева курсу |
| [AI07](#ai07) | P2 | Ризик | Незавершений резерв і очищення історії мають різні правила |
| [OPS02](#ops02) | P2 | Код | Перегляд операцій створює демонстраційні дані, частина перемикачів не має споживачів |
| [OPS04](#ops04) | P2 | Код | Нагадування біля півночі співвідноситься з датою перевірки |

<a id="map"></a>
## Запропоновані межі предметних контекстів (bounded contexts)

### Перевірка вихідної гіпотези

Проєкти Domain, Application, Infrastructure і Contracts допомагають контролювати напрям залежностей. Вони не задають тривалість життя факту. Один об’єкт `Subscription` зараз одночасно представляє намір оформити замовлення та тривалу угоду. Паралельно `User.PlanCode` використовується і як адміністративний вибір, і як результат платіжної події. В іншому місці три команди самостійно вирішують, що означає «завершити урок». Це два різні види помилки моделювання — кілька значень однієї назви та кілька власників одного рішення.

Пропоновані межі нижче логічні. Для першого кроку достатньо іменованих сценаріїв, перевірених портів і правил доступу до таблиць у чинних збірках. Кожен новий проєкт має виправдовуватися потребою ізолювати зміни або операційну відповідальність.

| Рішення і власник | Що належить йому | Що лишається у сусідів | Узгодженість і можлива початкова реалізація |
|---|---|---|---|
| Identity · обліковий запис | Підтвердження особи, сесії, MFA, способи входу, статус облікового запису, технічні ролі. | Профіль учня, комерційний стан, конкурсна статистика й виконання нагадувань мають свої життєві цикли. | Рішення про статус та відкликання сесій узгоджене в Identity. Зберегти нинішню ізоляцію паролів і токенів. |
| Профіль учня | Активна навчальна мова, цілі, режим занять, локаль UI, часовий пояс. | Доступні мови визначає реєстр. Результати placement та факти прогресу мають власні версії. | Спочатку виділити сценарії в Identity. Одна версія змін профілю, явний вибір активної мови. Зовнішнє читання через вузьку проєкцію. |
| Billing · угоди й фінансові документи | Намір checkout, угода, платіж, період, рахунок, повернення, коригування. | Дозвіл офлайн і місця в командах визначаються через права. Identity не обирає актуальний платіж. | Атомарно зберігати локальні фінансові факти, прийняту подію і повідомлення для отримувача. Провайдер має свій цикл підтвердження. |
| Права на продукт | Поєднання активної угоди, ручного винятку, адміністративних повноважень, строків і версії. | Суми та реквізити залишаються у Billing. В Identity зберігається проєкція на період переходу. | Почати з окремого резолвера біля чинного IEntitlementChecker. Затримку доставки робити видимою, для відкликання визначити окрему верхню межу. |
| Редагування і публікація | Чернетка документа, модулі, ревізії, перевірка, переклади саме цього контенту, випуск і зняття. | Каталог, offline і RAG читають версію опублікованого представлення. Прогрес посилається на стабільні id. | Спочатку спільна проєкція релізу в Content. Контракт версіонується. Оновлення індексів допускає затримку за явної політики вилучення. |
| Навчальна активність і винагороди | Спроба уроку, її позиція, зарахована тривалість, завершення, XP і правила добової мети. | Транспорт offline передає ті самі наміри. Команди, кабінет і рейтинг лише читають результати. | Утримати одну локальну транзакцію для одноразового результату й журналу. Матеріалізовану статистику можна відновити. |
| Практика, словник та повторення | Сесія вправ і відповіді, стан картки та розклад FSRS, факт помилки і її вирішення. | AI повертає оцінку чи завдання. Самостійно зараховувати спробу може лише навчальний сценарій. | Три локальні частини Content. Поточний EF-контекст дозволяє єдиний commit. Підстав розносити їх по процесах до перевірки транзакцій немає. |
| Команди та спільнота | Членство, виділені місця, призначення, згода на рейтинг, псевдонім. | Історію XP дає навчання. Облікові дані та статус видалення приходять з Identity. | Місце займається в транзакції членства. Звіт будується з фактів у межах мови та інтервалу членства. |
| AI як платформа | Виконання провайдера, квота, фізична спроба, безпечна відповідь, вартість та облік повтору. | Тьютор і рольова гра володіють розмовою, студія контенту — планом курсу, placement — рекомендацією. | Залишити платформний облік у Ai. Спершу виділити контракти запуску та завершення операції. Продуктові сценарії можуть залишитись у поточних збірках. |
| Переклад, озвучування і пошук | Публічний переклад та його походження, синтезований артефакт, відновлюваний пошуковий індекс. | Особиста історія, голосова спроба й текст опублікованого уроку мають інших власників і строки зберігання. | Розмежувати особисті і спільні дані. Не об’єднувати все, де є мовна модель, під одним власником за ознакою технології. |
| Життєвий цикл даних, сповіщення, операції | Координатор видалення збирає підтвердження. Відправник відповідає за доставку. Оператор запускає конкретне завдання. | Модулі видаляють або знеособлюють свої записи. Результат роботи засвідчує реальний виконавець. | Зберегти механізм квитанцій. Для доставки і retry потрібні адресований виконавець, ключ роботи, журнал спроб та умова завершення. |

### Контракти, які змінюються першими

Наведені назви — пропозиції для обговорення контрактів. Версія повідомлення задає його схему, версія джерела — порядок фактів одного власника. Це різні поля.

| Джерело → споживач | Мінімальне повідомлення чи запит | Повтор, запізнення і відмова |
|---|---|---|
| Billing → права | `SubscriptionChangedV1` — eventId, userId, subscriptionId, revision, status, plan, effectiveFrom, effectiveUntil. | Запис через outbox. Приймач зберігає inbox і внесок конкретної угоди атомарно, ігнорує повтори й старі версії, перераховує ефективне право з усіх джерел. |
| Права → API | `GetEffectiveAccess` — principalId, capability, scope, decision, sourceVersion, validUntil. | Критичні записи перевіряють актуальну версію. За недоступності явно відрізняти невідомий стан від підтвердженого free. |
| Видавець → каталог, offline, RAG | `PublishedLessonChangedV1` — lessonId, courseId, moduleId, release, доступність, мова, hash. Для вилучення — подія з id та версією вилучення. | Перевіряти порядок за версією. Старе оновлення не воскресить вилучену версію. Індекс можна перебудувати зі знімка та послідовності змін. |
| Плеєр та offline → навчання | `RecordLessonAction` — userId з контексту, lessonId, attemptId, actionId, kind, expectedRelease, sequence, deltaSeconds, payloadHash. | Рішення для того самого ключа стабільне. Зміна змісту за ключем дає конфлікт. Підтвердження лише після commit. |
| Практика → оцінювання AI | `AssessAnswer` — attemptId, тип вправи, версія критерію, мінімальні вхідні дані. | Недоступний провайдер не формує академічну помилку. Повтор повертає прийняту оцінку і не списує бюджет двічі. |
| AI-генератор → практика | `StartGeneratedPractice` — jobId, userId, launchId, версія набору, елементи. | Практика зберігає відповідність launchId → sessionId в одній транзакції зі створенням сесії. |
| Видалення → учасники | `EraseUserData` — requestId, subjectId, cutOff, policyVersion. Квитанція містить покриті категорії, лічильники і мотивовані винятки. | Повтор виконує пропущені категорії за версією політики. Критичні записи після cutOff заборонити або включити у фінальний повторний прохід. |

### Які рішення варто зберегти

- Доступ до даних іншого модуля через його Contracts уже дає опору для переходу. Зворотні посилання між функціями не доводять наявності циклу збірок. Розглядати їх за операцією і власником рішення.
- [FinishPlacementAttemptCommandHandler.cs L123](../../src/backend/Modules/Content/LangLab.Content.Application/Placement/FinishPlacementAttemptCommandHandler.cs#L123) викликає оцінювача через [IPlacementAssessor.cs L1](../../src/backend/Modules/Content/LangLab.Content.Contracts/IPlacementAssessor.cs#L1), а завершення лишається в Content на [FinishPlacementAttemptCommandHandler.cs L154](../../src/backend/Modules/Content/LangLab.Content.Application/Placement/FinishPlacementAttemptCommandHandler.cs#L154). Це приклад корисного розділення правила й постачальника оцінки.
- [TranslationAuditDispatcher.cs L25](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Translation/TranslationAuditDispatcher.cs#L25) доставляє факт з тим самим id. Подібний механізм варто оцінити для тарифу. Доцільність повторного використання залежить від підтримки порядку подій і повторної доставки.
- [EfTeamRepository.cs L202](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L202) уже використовує локальну транзакцію для місць. Зберегти інваріант у сховищі членства. Окремо перевірити одночасні запрошення на останнє місце через незалежні DbContext.
- Початковий варіант із фізичним поділом БД зробив би операції XP та помилок розподіленими саме там, де вже є розриви запису. Повернутися до цього рішення за незалежного масштабування, окремої команди-власника або доведеної потреби в ізоляції. До цього достатньо контрактів, тестів інваріантів і окремого власника кожної мутації.

<a id="detail"></a>
## Картки дефектів і прогалин

### Оплата, угоди і доступ

<a id="pay01"></a>
#### PAY01 · Повернення може змінити сторонній рахунок на повну суму

**P0 · SQL** · [До реєстру](#issues)

**Доказ.** [PaymentWebhookHandler.cs L155](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L155) обробляє повернення. Після пошуку за посиланнями на платіж [PaymentWebhookHandler.cs L238](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L238) переходить до клієнта й на [PaymentWebhookHandler.cs L245](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L245) бере перший оплачений рахунок. Сортування за датою — [EfBillingRepository.cs L97](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/EfBillingRepository.cs#L97). [PaymentSettlement.cs L88](../../src/backend/Modules/Billing/LangLab.Billing.Application/Payments/PaymentSettlement.cs#L88) позначає його поверненим, [Invoice.cs L83](../../src/backend/Modules/Billing/LangLab.Billing.Domain/Entities/Invoice.cs#L83) переносить усю суму зі знаком мінус. У Settlement не передається сума часткового повернення.

**Відтворено.** Для клієнта з двома рахунками по 999 передано повідомлення з невідомими посиланнями на транзакцію, відомим customer і `amount_refunded=1`. Отримано кредит-ноту на −999 для новішої угоди B, отримувачеві доступу передано free. З іншим id події для того самого невідомого платежу з’явилася друга кредит-нота. Це окремий сценарій від повтору одного eventId.

**Зміна.** Billing приймає повернення тільки за однозначним зв’язком із платіжною операцією. Відокремити ідентичність повідомлення від ідентичності повернення. Зберігати валюту, первинну суму, суму вже підтверджених коригувань і семантику поля постачальника. Нерозпізнану подію зберегти для звірки без зміни документа чи прав. Повне, часткове повернення й вплив на підписку розглядати як окремі рішення.

**Приймання.** Два рахунки, невідомий платіж, два eventId — нуль нових фінансових документів і незмінні права. Для впізнаного часткового повернення зарахувати лише підтверджену різницю. Сума коригувань за вихідним платежем не перевищує його суму. Паралельний повтор однієї операції має той самий результат.

<a id="pay02"></a>
#### PAY02 · Оплата збережена, повтор події не відновлює тариф

**P0 · SQL** · [До реєстру](#issues)

**Доказ.** [PaymentSettlement.cs L72](../../src/backend/Modules/Billing/LangLab.Billing.Application/Payments/PaymentSettlement.cs#L72) записує рахунок і статус до виклику [PaymentSettlement.cs L76](../../src/backend/Modules/Billing/LangLab.Billing.Application/Payments/PaymentSettlement.cs#L76). Зміна тарифу має інший DbContext і свій commit у [UserBillingPlanSyncService.cs L21](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/UserBillingPlanSyncService.cs#L21). Повтор минає гілку активації на [PaymentWebhookHandler.cs L76](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L76), після чого [PaymentWebhookHandler.cs L165](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L165) записує Processed. Для відсутнього користувача [UserBillingPlanSyncService.cs L16](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/UserBillingPlanSyncService.cs#L16) повертає керування без результату.

**Відтворено.** У локальному обробнику з історичним імітатором шлюзу підмінено лише одержувача зміни плану. Перший виклик завершується винятком. Після очищення ChangeTracker маємо Active, один рахунок, нуль записаних подій і значення free в імітаторі. Відновлено отримувача, повторено ту ж подію. Один рахунок, одна подія, free й один загальний виклик синхронізації. Реальну БД Identity у цьому експерименті замінено контрольованим портом.

**Зміна.** В одній транзакції Billing зберегти оплату, рахунок, результат прийому webhook і подію зміни угоди. Окремий виконавець доставляє подію до підтвердження. У приймачі зберегти inbox і нову версію внеску угоди. Аварія після commit приймача і до підтвердження має бути безпечною. Не робити зовнішній HTTP-виклик усередині відкритої SQL-транзакції.

**Приймання.** Імітувати відмову до, після кожного commit та перед підтвердженням. Після відновлення — один рахунок і одне ефективне право. Неідентифікований користувач має явний стан розбору. Клієнт бачить «очікується підтвердження». Для старих записів додати звіт про розбіжності та кероване відновлення пропущених подій.

<a id="pay03"></a>
#### PAY03 · Скасування старої угоди обнуляє чинний план

**P0 · SQL** · [До реєстру](#issues)

**Доказ.** [PaymentWebhookHandler.cs L143](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L143) при видаленні підписки встановлює free для всієї особи. [IUserBillingPlanSync.cs L5](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/IUserBillingPlanSync.cs#L5) не передає джерело права, id угоди й порядок зміни. Інший запис у те саме поле виконує [UpdateAdminUserCommandHandler.cs L103](../../src/backend/Modules/Identity/LangLab.Identity.Application/AdminUsers/UpdateAdminUserCommandHandler.cs#L103). Ризик стосується і повернення через [PaymentSettlement.cs L101](../../src/backend/Modules/Billing/LangLab.Billing.Application/Payments/PaymentSettlement.cs#L101).

**Відтворено.** Для одного користувача завершено A й B. Обидві угоди Active. Після події видалення A стан A став Canceled, B залишився Active, останнє значення в приймачі плану — free. Потрібне продуктове рішення, чи допустимі дві одночасні угоди. В обох варіантах результат зараз суперечливий.

**Зміна.** Зберігати внески угод за subscriptionId. Якщо одночасно дозволена одна, нова активація атомарно змінює чинну угоду й визначає подальшу долю старої. Інакше права обчислювати за всіма активними джерелами. Ручний виняток має автора, причину, межу часу та окреме правило пріоритету.

**Приймання.** Послідовності A+, B+, A− і A+, A−, B+ дають однаковий доступ для B. Додати прострочення винятку оператора, дві різні редакції однієї події та відсутність платежів у користувача з окремою ручною пільгою.

<a id="pay04"></a>
#### PAY04 · Невідомий зовнішній ідентифікатор і запізніла подія змінюють іншу підписку

**P0 · SQL** · [До реєстру](#issues)

**Доказ.** Після невдалого точного пошуку [PaymentWebhookHandler.cs L194](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L194) обирає останню угоду за клієнтом або метаданими на [PaymentWebhookHandler.cs L207](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L207) та [PaymentWebhookHandler.cs L215](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L215). [PaymentWebhookHandler.cs L92](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L92) виконує Activate для знайденої угоди. [Subscription.cs L48](../../src/backend/Modules/Billing/LangLab.Billing.Domain/Entities/Subscription.cs#L48) скидає прапорці скасування. Для невирішеного посилання шлях також може закінчитися Processed на [PaymentWebhookHandler.cs L166](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L166).

**Відтворено.** Видалення невідомої зовнішньої підписки X відомого клієнта скасувало останню B. Потім під час обробки invoice.paid за B зафіксовано повторний перехід до Active і premium. Час створення попередньої події не був умовою рішення. Реальний порядок доставки провайдера не моделювався.

**Зміна.** Якщо конкретний id відомий, але зв’язок відсутній, перевести повідомлення у стан очікування зіставлення. Зберегти подію для повтору після надходження checkout. Для переходів після скасування перевіряти версію джерела, бізнес-період та авторитетний стан угоди. Явно відокремити поновлення від запізнілої оплати за минулий період.

**Приймання.** Невідома X не змінює B. Платіж до прив’язки checkout зараховується після звірки один раз. Платіж за старий період не поновлює скасовану угоду. Паралельні події не створюють кілька зв’язків на один зовнішній id.

<a id="pay05"></a>
#### PAY05 · Незавершене оформлення замовлення приховує чинну підписку

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [CreateCheckoutSessionCommandHandler.cs L124](../../src/backend/Modules/Billing/LangLab.Billing.Application/Checkout/CreateCheckoutSessionCommandHandler.cs#L124) додає угоду, [Subscription.cs L37](../../src/backend/Modules/Billing/LangLab.Billing.Domain/Entities/Subscription.cs#L37) задає Incomplete. [EfBillingRepository.cs L39](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/EfBillingRepository.cs#L39) сортує тільки за CreatedAtUtc. Один запит обслуговує [GetMySubscriptionQueryHandler.cs L9](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/GetMySubscriptionQueryHandler.cs#L9), [CancelMySubscriptionCommandHandler.cs L15](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/CancelMySubscriptionCommandHandler.cs#L15) і [ResumeMySubscriptionCommandHandler.cs L14](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/ResumeMySubscriptionCommandHandler.cs#L14).

**Відтворено.** Після активної A через хвилину створено checkout B без завершення. Читання показало Incomplete. Команда скасування повернула DomainFailure. Активна A у SQL існувала незалежно від невдалого оновлення її права.

**Зміна.** Розвести незавершений намір checkout і чинну підписку. Для сумісності DTO залишити поле статусу чинної угоди, додати незалежний стан очікування. При кількох активних вимагати однозначне правило вибору або id цільової угоди. Новий checkout з тим самим ключем наміру має повертати той самий результат.

**Приймання.** Покинутий checkout не змінює видимий чинний план. Перевірити скасування A, поновлення A, прострочення B та дві спроби з однаковим часом створення.

<a id="pay06"></a>
#### PAY06 · Успіх локальної команди не підтверджує виконання у провайдера

**P1 · Код** · [До реєстру](#issues)

**Доказ.** HTTP-шляхи [BillingEndpoints.cs L131](../../src/backend/LangLab.Api/Endpoints/BillingEndpoints.cs#L131), [BillingEndpoints.cs L145](../../src/backend/LangLab.Api/Endpoints/BillingEndpoints.cs#L145) та [BillingEndpoints.cs L201](../../src/backend/LangLab.Api/Endpoints/BillingEndpoints.cs#L201) викликають обробники зміни локального стану. [CancelMySubscriptionCommandHandler.cs L21](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/CancelMySubscriptionCommandHandler.cs#L21) і [ResumeMySubscriptionCommandHandler.cs L20](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/ResumeMySubscriptionCommandHandler.cs#L20) зберігають параметри в БД. [AdminIssueRefundCommandHandler.cs L16](../../src/backend/Modules/Billing/LangLab.Billing.Application/Invoices/AdminIssueRefundCommandHandler.cs#L16) створює внутрішнє коригування. У [IPaymentGateway.cs L5](../../src/backend/Modules/Billing/LangLab.Billing.Application/IPaymentGateway.cs#L5) є checkout, portal та перевірка webhook. Операцій скасування, поновлення й повернення в цьому контракті немає. [BillingDataRetentionHandler.cs L69](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Retention/BillingDataRetentionHandler.cs#L69) також скасовує локально.

**Наслідок.** Видимий статус може випереджати фактичний стан зовнішньої угоди. Це спостереження за реалізацією. Списання провайдером після локального скасування не перевірялося. Окремо вирішити, чи «повернення» в адмінці означає грошову операцію або внесення вже проведеного коригування.

**Зміна.** Для керованих провайдером угод обрати один шлях для кожної дії — портал, команда з підтвердженням або реєстрація вже проведеної операції. Зберігати intentId і статус очікування. За неоднозначного результату звіряти стан. Обробка видалення користувача потребує власного рішення щодо чинних угод.

**Приймання.** Імітувати відмову, втрату відповіді, callback перед HTTP-відповіддю, два повтори, скасування при видаленні та повтор після відновлення. Відображений статус узгоджений із підтвердженням відповідної системи.

<a id="pay07"></a>
#### PAY07 · Два незалежні кеші бачать різні права після зміни плану

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [UserEntitlementChecker.cs L14](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/UserEntitlementChecker.cs#L14) кешує результат у IMemoryCache на п’ять хвилин. [UserBillingPlanSyncService.cs L23](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/UserBillingPlanSyncService.cs#L23) очищає кеш поточного екземпляра. [UserSessionMiddleware.cs L47](../../src/backend/LangLab.Api/Middleware/UserSessionMiddleware.cs#L47) бере з нього права. Профіль має подібний механізм у [CachedUserSessionProfileReader.cs L14](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/CachedUserSessionProfileReader.cs#L14).

**Відтворено.** Два незалежні DbContext та два MemoryCache звертаються до однієї БД. B читає free, A зберігає premium. Після commit БД і A повертають premium, B повертає free. Два реальні процеси не запускалися. Для зниження тарифу за тією ж схемою є ризик застарілих прав у протилежний бік.

**Зміна.** Задати максимальну припустиму затримку для кожного класу дій. Інвалідувати всі копії за версією або читати актуальну проєкцію в точці рішення. Пізнє заповнення кешу не повинно переписати новішу версію. Для некритичних показів залишити обмежений кеш.

**Приймання.** Два хости, підвищення та зниження плану, прострочена подія, зміна профілю і повернення хоста після перерви. Метрика — найбільше відставання фактичного рішення від версії джерела.

<a id="pay08"></a>
#### PAY08 · Перелік функцій плану, пільговий період і фактичний доступ

**P2 · Питання** · [До реєстру](#issues)

**Доказ.** [BillingDbContext.cs L49](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/BillingDbContext.cs#L49), [BillingDbContext.cs L57](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/BillingDbContext.cs#L57) і [BillingDbContext.cs L65](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/BillingDbContext.cs#L65) описують можливості планів рядками. [PlanEntitlements.cs L69](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Domain/Constants/PlanEntitlements.cs#L69) використовує інші ключі й окремі правила. [PaymentWebhookHandler.cs L108](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L108) ставить PastDue та час завершення пільги. [UserEntitlementChecker.cs L26](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/UserEntitlementChecker.cs#L26) читає код плану й роль. У перевіреному коді немає самостійної процедури завершення доступу за GracePeriodEndUtc. У [CreateTeamCommandHandler.cs L29](../../src/backend/Modules/Content/LangLab.Content.Application/Teams/CreateTeamCommandHandler.cs#L29) кількість місць задає запит, subscriptionId має значення null.

**Рішення.** З’ясувати, чи тексти планів суто маркетингові, як прив’язуються місця, чи існує підтвердження завершення пільги від провайдера, що означає обмеження рівнів. Узгодити єдину матрицю можливостей і переклад зовнішнього коду у внутрішні правила. Обробляти час через тестовий годинник. До погодження не виставляти довільні квоти чи блокування.

**Приймання.** Перевірити кожну обіцяну можливість для free, premium, team та оператора, момент до й після завершення пільги, відсутній наступний webhook і поведінку чинної команди після зміни плану.

### Навчання, каталог і доставка матеріалів

<a id="lrn01"></a>
#### LRN01 · Конкурентні завершення гублять XP, час і кількість уроків

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [CompleteLessonCommandHandler.cs L69](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/CompleteLessonCommandHandler.cs#L69) читає статистику до запису. [UserLanguageStats.cs L40](../../src/backend/Modules/Content/LangLab.Content.Domain/Entities/UserLanguageStats.cs#L40), [UserLanguageStats.cs L50](../../src/backend/Modules/Content/LangLab.Content.Domain/Entities/UserLanguageStats.cs#L50) та [UserLanguageStats.cs L60](../../src/backend/Modules/Content/LangLab.Content.Domain/Entities/UserLanguageStats.cs#L60) змінюють локальні значення. На [ContentDbContext.cs L243](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs#L243) налаштовано унікальність користувача й мови, перевірки версії підсумку немає. [CompleteLessonCommandHandler.cs L159](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/CompleteLessonCommandHandler.cs#L159) зберігає вже розраховані значення.

**Відтворено.** Для існуючого нульового рядка статистики запущено два реальні обробники завершення з різними уроками, ключами й незалежними з’єднаннями. Перший зробив читання, другий зберігся до SQL-запису першого. У БД дві завершені позиції, сума XP-транзакцій 40. Результат зведення — 20 XP, 60 секунд й один урок замість 40, 120 і двох. Це керований порядок чергування, без оцінки частоти в реальному трафіку.

**Зміна.** Зберегти факти завершення й XP джерелом відновлення. Запровадити перевірку версії статистики з повтором усього рішення на свіжих даних або атомарне оновлення лічильників і серіалізацію залежних від дати правил за користувачем і мовою. Вибір перевірити під навантаженням. Простий повтор SaveChanges зі старими числами небезпечний.

**Приймання.** Відтворити обидва порядки, одночасне створення першого рядка та перехід через добову мету. Для кожної мови підсумок узгоджується з журналом, бонус нараховано один раз. Окремо звірити історичні розбіжності до застосування коригувань.

<a id="lrn02"></a>
#### LRN02 · Повтор завершення вдруге збільшує тривалість уроку

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** Маршрут [ProgressEndpoints.cs L115](../../src/backend/LangLab.Api/Endpoints/ProgressEndpoints.cs#L115). Оновлення позиції на [CompleteLessonCommandHandler.cs L60](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/CompleteLessonCommandHandler.cs#L60) передує перевіркам [CompleteLessonCommandHandler.cs L71](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/CompleteLessonCommandHandler.cs#L71) та [CompleteLessonCommandHandler.cs L141](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/CompleteLessonCommandHandler.cs#L141). [LessonProgress.cs L79](../../src/backend/Modules/Content/LangLab.Content.Domain/Entities/LessonProgress.cs#L79) додає тривалість. Окремий шлях [RecordPositionCommandHandler.cs L35](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/RecordPositionCommandHandler.cs#L35) раніше перевіряє повтор і передає нуль. Ключ події в [StudentProgressRepository.cs L96](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/StudentProgressRepository.cs#L96) перевіряється без користувача, індекс [ContentDbContext.cs L217](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs#L217) глобальний.

**Відтворено.** Двічі виконано один CompleteLessonRequest з однаковим EventId і 60 секундами. Після першого commit у позиції, статистиці та активності було по 60. Після другого — 120, 60, 60. XP тримався на 20. Тест одноразового XP [StudentProgressHandlerTests.cs L15](../../src/backend/Modules/Content/LangLab.Content.Tests/StudentProgressHandlerTests.cs#L15) не доводить однократність усіх лічильників.

**Зміна.** Перевіряти ключ дії і відбиток вхідних даних до зміни агрегатів. Зберігати прийняту дельту й відтворюваний результат. Контракт має розрізняти повтор завершення, нове відвідування, повторну спробу та новий часовий інтервал. Визначити простір ключів для кількох клієнтів.

**Приймання.** Усі три тривалості за точного повтору лишаються 60. Новий інтервал додається один раз. Інший учень з таким самим локальним ключем не втрачає свою активність. Інші дані під використаним ключем повертають конфлікт.

<a id="lrn03"></a>
#### LRN03 · Онлайн, офлайн і прямий complete мають різні наслідки

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [CatalogEndpoints.cs L132](../../src/backend/LangLab.Api/Endpoints/CatalogEndpoints.cs#L132) спочатку зберігає позицію з commit у [PublicCatalogRepository.cs L302](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L302) або [PublicCatalogRepository.cs L307](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L307). На [CatalogEndpoints.cs L138](../../src/backend/LangLab.Api/Endpoints/CatalogEndpoints.cs#L138) викликає завершення, на [CatalogEndpoints.cs L146](../../src/backend/LangLab.Api/Endpoints/CatalogEndpoints.cs#L146) повертає перший результат. Повернене значення другого Outcome не перевіряється. Виняток другого виклику також можливий після першого commit. Offline викликає [SyncActionsCommandHandler.cs L91](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L91) та [EfOfflineSyncRepository.cs L121](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Offline/EfOfflineSyncRepository.cs#L121) без обробника нагород.

**Відтворено.** Для одного опублікованого уроку offline повернув Applied, записав завершення і 900 секунд, не створив активності та XP. Наступні 900 збільшили тривалість до 1 200, оскільки [SyncActionsCommandHandler.cs L90](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L90) допускає 7 200, [LessonProgress.cs L45](../../src/backend/Modules/Content/LangLab.Content.Domain/Entities/LessonProgress.cs#L45) при створенні не застосовує верхню межу оновлення, а [LessonProgress.cs L79](../../src/backend/Modules/Content/LangLab.Content.Domain/Entities/LessonProgress.cs#L79) використовує 300. Прямий complete іншого учня створив активність та 20 XP. Різниця станів доведена. Право на XP офлайн і семантику пакетної тривалості треба закріпити як вимоги.

**Зміна.** Створити в навчанні одну команду приймання дії з походженням, типом і стратегією зарахування часу. Вхід через HTTP, offline і фоновий повтор викликає ту саму політику. Коли діє окреме обмеження нагород офлайн, зберігати явну причину й статус, який бачить клієнт.

**Приймання.** Таблиця тестів для 0, 299, 300, 301 і 900 секунд на створенні й оновленні. Порівняти статус, позицію, активність, статистику, XP та streak для трьох входів. Після збою між записами немає повідомлення про остаточний успіх неповної дії.

<a id="lrn04"></a>
#### LRN04 · Запізнілий reset може скасувати новіше завершення

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [OfflineSyncModels.cs L33](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/OfflineSyncModels.cs#L33) передає OccurredAtUtc, id дії та редакцію. [SyncActionsCommandHandler.cs L35](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L35) обробляє список у переданому порядку. На [SyncActionsCommandHandler.cs L79](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L79) є перевірка старішої додатної редакції. [EfOfflineSyncRepository.cs L125](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Offline/EfOfflineSyncRepository.cs#L125) застосовує reset до наявної позиції. Поняття покоління спроби відсутнє.

**Відтворено.** Після завершень у моменти T та T+1 хв доставлено reset, який відбувся в T−3 хв. Використано новий id події. Відповідь Applied, новий стан 5%, IsCompleted=false. Локальний номер редакції уроку в усіх трьох випадках однаковий.

**Зміна.** Окремо версіонувати випуск уроку, спробу користувача й номер зміни. Явний reset починає наступне покоління. Реальний час пристрою залишити для діагностики. Для конфлікту двох пристроїв визначити політику збереження останнього підтвердженого результату й відновлення локальної чернетки.

**Приймання.** Старий reset і стара відповідь після нового reset не змінюють нове покоління. Свіжий reset працює. Перестановка, два пристрої, інший часовий пояс і повтор після втрати відповіді мають визначений результат.

<a id="lrn05"></a>
#### LRN05 · Синхронізація підтверджує дії, зміст яких не виконано

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [OfflineSyncModels.cs L36](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/OfflineSyncModels.cs#L36) згадує lesson_progress і exercise_attempt. Ключі перевіряються на [SyncActionsCommandHandler.cs L45](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L45) та [SyncActionsCommandHandler.cs L52](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L52), а єдина мутація на [SyncActionsCommandHandler.cs L91](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs#L91) стосується позиції. [OfflineSyncEvent.cs L32](../../src/backend/Modules/Content/LangLab.Content.Domain/Offline/OfflineSyncEvent.cs#L32) нормалізує Kind. У події є статус, але відбитка команди немає. Повторний ключ повертає Duplicate незалежно від попередньої причини.

**Відтворено.** Для exercise_attempt на другому уроці з редакцією 99 при поточній 1 отримано Applied, завершений LessonProgress і нуль ExerciseAttempts. Той самий ключ з іншим уроком дав Duplicate. Інший ключ із невідомим Kind також отримав Applied. Перший приклад поєднує кілька умов. Ізольована перевірка Kind підтверджується окремим викликом із невідомим значенням для видимого уроку.

**Зміна.** Дозволити тільки підтримувані типи з окремими схемами. До реалізації повноцінної спроби повернути явний результат «тип не підтримується». Перевіряти майбутню й відсутню версії за правилами версії клієнта. Зберігати відбиток, попередній результат і стабільну причину відмови.

**Приймання.** За невідомого типу прогрес не змінюється. Точний повтор віддає первинний результат, змінений payload дає конфлікт. Тестувати також дві однакові дії у пакеті, паралельні пакети й обмеження довжини полів. Погодити формат з [клієнтською чергою](frontend-refactoring-plan.md#off2) до ввімкнення суворого режиму.

<a id="lrn06"></a>
#### LRN06 · Спроба або рейтинг картки можуть зберегтися без зміни журналу помилок

**P1 · Ризик** · [До реєстру](#issues)

**Доказ.** [SubmitPracticeAnswerCommandHandler.cs L46](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/SubmitPracticeAnswerCommandHandler.cs#L46) повертає існуючу спробу. Перша спроба записується на [SubmitPracticeAnswerCommandHandler.cs L195](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/SubmitPracticeAnswerCommandHandler.cs#L195), стан помилки — пізніше на [SubmitPracticeAnswerCommandHandler.cs L233](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/SubmitPracticeAnswerCommandHandler.cs#L233). [RateCardCommandHandler.cs L28](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Reviews/RateCardCommandHandler.cs#L28) повертає дані попереднього оцінювання. Окремі збереження на [RateCardCommandHandler.cs L70](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Reviews/RateCardCommandHandler.cs#L70) і [RateCardCommandHandler.cs L103](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Reviews/RateCardCommandHandler.cs#L103) утворюють той самий розрив для словника.

**Наслідок.** Якщо другий запис падає, звичайний повтор може не відновити помилку. Повтор ключа оцінки для іншої картки також може повернути інформацію першої. Збій другого commit у цих двох обробниках спеціально не ін’єктувався.

**Зміна.** Залишити планування FSRS у словнику, оцінку — у практиці, а реєстрацію помилки зробити спільним локальним учасником запису. Якщо журнал стає проєкцією, подія записується атомарно з первинним результатом. Прив’язати ключ до типу дії, предмета й оцінки.

**Приймання.** Кинути виняток перед записом помилки для неправильної відповіді, повторного Again і успішного виправлення. Після відновлення інтервал змінений один раз, журнал узгоджений, черга не містить фантомних елементів.

### Публікація, пошук і життєвий цикл уроку

<a id="pub01"></a>
#### PUB01 · Плеєр, пакет і пошукове джерело по-різному трактують чернетку модуля

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [GetPublishedLessonQueryHandler.cs L26](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/GetPublishedLessonQueryHandler.cs#L26) фільтрує модулі, на [GetPublishedLessonQueryHandler.cs L91](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/GetPublishedLessonQueryHandler.cs#L91) перевіряє позицію уроку. [GetCourseProgressQueryHandler.cs L20](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/GetCourseProgressQueryHandler.cs#L20) теж фільтрує дерево. [EfOfflineSyncRepository.cs L30](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Offline/EfOfflineSyncRepository.cs#L30) відбирає опубліковані уроки без перевірки статусу батьківського модуля. На [EfOfflineSyncRepository.cs L80](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Offline/EfOfflineSyncRepository.cs#L80) та [CatalogOperations.cs L25](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Catalog/CatalogOperations.cs#L25) у предикаті є урок і курс. Водночас демонстрація на [CatalogOperations.cs L69](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Catalog/CatalogOperations.cs#L69) враховує модуль.

**Відтворено.** Опублікований курс A1 має модулі A Published та B Draft. Обидва уроки мають статус Published. Для уроку B плеєр повернув DomainFailure. Маніфест містив обидва уроки. Перевірка sync повернула IsPublished=true. Індексатор отримав Published=true та Visibility=Public від джерела. Фактичну появу в зовнішньому пошуку цей дослід не вимірював.

**Зміна.** Власник релізу надає придатний для SQL предикат і контракт читання конкретної опублікованої версії. Застосувати до дерева, окремого уроку, offline, статистики курсу, джерела RAG і переліку призначень. Відокремити статус публікації від оцінки тарифу та режиму preview.

**Приймання.** Перебрати всі комбінації Published і Draft для курсу, модуля й уроку, додати архівацію і зміну стану після завантаження. Публічні споживачі отримують однакову множину id за однакових прав. Виправлення супроводити перебудовою індексу й інвалідацією виданих пакетів.

<a id="pub02"></a>
#### PUB02 · Різні пакети мають однакові версію та контрольну суму

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [GetCourseManifestQueryHandler.cs L30](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/GetCourseManifestQueryHandler.cs#L30) підсумовує номери ревізій, [GetCourseManifestQueryHandler.cs L34](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/GetCourseManifestQueryHandler.cs#L34) хешує лише частину полів. У відповідь на [GetCourseManifestQueryHandler.cs L44](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/GetCourseManifestQueryHandler.cs#L44) потрапляє більше даних, зокрема назва модуля, опис, локаль і програма.

**Відтворено.** Після зміни назви опублікованого модуля та повторного читання з БД ModuleTitle змінився, ManifestVersion і ChecksumSha256 залишилися однаковими. Клієнт, що довіряє цим маркерам, не може розпізнати зміну.

**Зміна.** Ввести версію схеми пакета й канонічне представлення всього вмісту, важливого для відтворення. Виключити GeneratedAtUtc, сам checksum та інші нестабільні технічні поля. За потреби монотонного номера версіонувати випуск курсу замість суми ревізій. Узгодити із [планом клієнта](frontend-refactoring-plan.md#off1).

**Приймання.** Виміряти зміни лише назви модуля, theory, examples, порядку, локалі, cover та видалення останнього уроку. Незмінний знімок із новим часом видачі має той самий хеш, кожна змістовна зміна — інший.

<a id="pub03"></a>
#### PUB03 · Фізично видалений урок може залишитися в RAG

**P1 · Ризик** · [До реєстру](#issues)

**Доказ.** [DeleteAdminLessonCommandHandler.cs L18](../../src/backend/Modules/Content/LangLab.Content.Application/AdminCourses/DeleteAdminLessonCommandHandler.cs#L18) викликає [AdminContentRepository.cs L199](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/AdminContentRepository.cs#L199). [CatalogOperations.cs L19](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Catalog/CatalogOperations.cs#L19) будує послідовність лише з наявних рядків. [KnowledgeReindexHandler.cs L11](../../src/backend/Modules/Ai/LangLab.Ai.Application/Retrieval/KnowledgeReindexHandler.cs#L11) архівує побачений неопублікований елемент. Відсутній id не з’явиться в цьому циклі. [KnowledgeSearchReader.cs L50](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/KnowledgeSearchReader.cs#L50) перевіряє стан власного chunk. [KnowledgeRetrievalService.cs L78](../../src/backend/Modules/Ai/LangLab.Ai.Application/Retrieval/KnowledgeRetrievalService.cs#L78) зберігає SQL і далі синхронізує векторний індекс.

**Наслідок.** Для вже проіндексованого, а потім фізично видаленого уроку потрібна окрема ознака вилучення або звірка множин. Поточний тест [KnowledgeRetrievalTests.cs L46](../../src/backend/LangLab.Api.Tests/KnowledgeRetrievalTests.cs#L46) дає підстави зберегти сценарій явної архівації. Повний сценарій фізичного видалення з живим векторним сховищем не виконувався.

**Зміна.** Записувати версійовану подію зняття або вилучення разом із рішенням видавця. Додати контрольну звірку за повним успішним знімком. Не трактувати порожній частковий чи обірваний імпорт як сигнал видалити решту. Для SQL і вектора підтримувати повторне відновлення розбіжностей.

**Приймання.** Опублікувати, проіндексувати, зняти з публікації, повторно опублікувати, фізично вилучити тестовий документ та повторити стару подію. У всіх пошукових режимах повертається лише остання дозволена редакція. Обірваний обхід не деактивує неотримані сторінки.

<a id="pub04"></a>
#### PUB04 · Видалення авторського уроку стирає позицію учня, але залишає XP

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [DeleteAdminLessonCommandHandler.cs L12](../../src/backend/Modules/Content/LangLab.Content.Application/AdminCourses/DeleteAdminLessonCommandHandler.cs#L12) перевіряє наявність уроку. У [ContentDbContext.cs L198](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs#L198) задано каскад для LessonProgress, натомість [ContentDbContext.cs L220](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs#L220) залишає LearningActivity з порожнім зовнішнім ключем. Зведення поточного курсу [GetCourseProgressQueryHandler.cs L26](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/GetCourseProgressQueryHandler.cs#L26) враховує тільки видимі уроки.

**Відтворено.** На тестовій копії видалено урок з завершеним результатом через реальний адміністративний обробник. Залишилося 0 рядків прогресу цього учня, 20 XP і 1 активність з LessonId=null. Це доводить різну тривалість життя записів. Збереження вже зароблених XP саме по собі може бути правильним.

**Зміна.** Розрізнити структуру чинного курсу та історичний факт навчання. Для використаного уроку передбачити архівацію або стабільну історичну ідентичність з мінімальним знімком версії. Фізичне видалення невиданих чернеток залишити простим. Перевірити видалення батьківського модуля й механізм оновлення курсу імпортером.

**Приймання.** Порівняти архівування, повернення, фізичне вилучення і заміну уроку іншою редакцією. Поточний знаменник курсу перебудовується за погодженим правилом. Для заробленого результату існує пояснення без збереження зайвого тексту чи персональних даних. Повторна публікація не видає випадкові другі XP.

<a id="pub05"></a>
#### PUB05 · Після зміни перекладу в кеші каталогу залишаються старі дані

**P2 · Ризик** · [До реєстру](#issues)

**Доказ.** [AdminTaxonomyEndpoints.cs L160](../../src/backend/LangLab.Api/Endpoints/AdminTaxonomyEndpoints.cs#L160) викликає [UpsertTranslationCommandHandler.cs L20](../../src/backend/Modules/Content/LangLab.Content.Application/Taxonomy/UpsertTranslationCommandHandler.cs#L20). Три гілки оновлення завершуються SaveChanges, реалізація на [EfTaxonomyRepository.cs L252](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Taxonomy/EfTaxonomyRepository.cs#L252) делегує в БД. [PublicCatalogRepository.cs L31](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L31) кешує список з локаллю, [PublicCatalogRepository.cs L142](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L142) кешує представлення за slug. Локалізовані поля читаються на [PublicCatalogRepository.cs L113](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L113) та [PublicCatalogRepository.cs L172](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L172). Очищення за CatalogTag є в [CmsRepository.cs L372](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Cms/CmsRepository.cs#L372) та [AdminContentRepository.cs L242](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/AdminContentRepository.cs#L242). У перевіреній гілці таксономії аналогічного виклику немає.

**Наслідок.** Одразу після редагування можуть співіснувати різні версії тексту. Пошук з текстом обходить кеш на [PublicCatalogRepository.cs L26](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Repositories/PublicCatalogRepository.cs#L26). Перевірити на прогрітому кеші, чи одна сторінка показує свіжий текст, коли інша ще використовує попередній. Наведені в коді TTL — 5 хвилин та 2 хвилини для локального рівня, фактичний інтервал не виміряно.

**Зміна й приймання.** Після успішного commit видавець інвалідує залежні представлення або підвищує версію проєкції. Перевірити створення, зміну та видалення перекладу з переходом на запасний текст. Порівняти список, пошук, slug і пакет на двох хостах. Розмежувати локалізацію контенту та кеш провайдера машинного перекладу.

### Дані користувача, профіль і команди

<a id="del01"></a>
#### DEL01 · Після підтвердження видалення в Content команда досі бачить email учасника

**P0 · SQL** · [До реєстру](#issues)

**Доказ.** [PrivacyDataRequestService.cs L156](../../src/backend/Modules/Identity/LangLab.Identity.Application/Privacy/PrivacyDataRequestService.cs#L156) збирає підтвердження модулів. [ContentDataRetentionHandler.cs L129](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Retention/ContentDataRetentionHandler.cs#L129) приймає вже наявну квитанцію, на [ContentDataRetentionHandler.cs L135](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Retention/ContentDataRetentionHandler.cs#L135) починає чистити записи й на [ContentDataRetentionHandler.cs L162](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Retention/ContentDataRetentionHandler.cs#L162) створює квитанцію. [TeamEntities.cs L49](../../src/backend/Modules/Content/LangLab.Content.Domain/Teams/TeamEntities.cs#L49) зберігає копію імені та email. [GetTeamProgressQueryHandler.cs L28](../../src/backend/Modules/Content/LangLab.Content.Application/Teams/GetTeamProgressQueryHandler.cs#L28) читає активних учасників, на [GetTeamProgressQueryHandler.cs L41](../../src/backend/Modules/Content/LangLab.Content.Application/Teams/GetTeamProgressQueryHandler.cs#L41) повертає контакти. [LeaderboardEntities.cs L9](../../src/backend/Modules/Content/LangLab.Content.Domain/Leaderboards/LeaderboardEntities.cs#L9) окремо зберігає псевдонім і згоду.

**Відтворено.** Два виклики модуля з одним requestId. Квитанція засвідчила видалення двох записів позицій. У команді залишився активний запис з початковим email, збереглися активний псевдонім і п’ять OfflineSyncEvents з userId. Штатний GetTeamProgress від імені власника команди після другого виклику повернув email. Викликався саме модульний крок, без повного HTTP-процесу видалення облікового запису.

**Зміна.** Насамперед закрити показ видалених контактів у проєкціях і визначити безпечне виключення з команд. Для власника команди потрібна передача відповідальності або закриття. Інвентаризувати запрошення за адресою, псевдоніми, відповіді placement, досягнення, звернення, чергу offline та похідні дані. Для кожної категорії встановити «видалити», «знеособити» або обґрунтоване зберігання з відокремленням від звичайного читання.

**Приймання.** Перевірити активного, виключеного учасника та власника. Після завершення немає відкритого контакту у звіті, рейтингу, запрошеннях та експорті іншої особи. Переривання посередині процесу й повтор не дублюють лічильники. Старі квитанції обробляються окремою версійованою процедурою. Повтор старого requestId сам по собі проблему не виправляє.

<a id="del02"></a>
#### DEL02 · Завершення очищення AI не прибирає зв’язок користувача з workflow

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [AgentWorkflowRun.cs L8](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/AgentWorkflowRun.cs#L8) містить UserId, [AgentWorkflowRun.cs L13](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/AgentWorkflowRun.cs#L13) містить StepsJson. Модель налаштована на [AiDbContext.cs L389](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs#L389). [AiDataRetentionHandler.cs L189](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Retention/AiDataRetentionHandler.cs#L189) видаляє низку категорій і на [AiDataRetentionHandler.cs L220](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Retention/AiDataRetentionHandler.cs#L220) окремо знеособлює журнали виконань. Квитанція записується на [AiDataRetentionHandler.cs L227](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Retention/AiDataRetentionHandler.cs#L227).

**Відтворено.** Додано завершений workflow із порожнім списком кроків і службовим trace. Після виклику AiDataRetentionHandler квоти видалені, квитанція містить п’ять видалених записів, але один AgentWorkflowRun з початковим UserId залишився. Вміст реальних запитів учнів у цьому тесті не використовувався.

**Зміна.** Встановити строк та призначення зберігання workflow, включно з parent run, trace і даними кроків. Якщо потрібна агрегована телеметрія, відділити її від зв’язку з особою. Узгодити з експортом і фоновим очищенням. План виправлення чинних квитанцій погодити з DEL01.

**Приймання.** Створити синтетичний parent і child, завершену і перервану спроби. Після видалення не лишається непередбаченого зв’язку через UserId, trace чи текст кроків. Другий запуск не змінює підтверджений результат.

<a id="del03"></a>
#### DEL03 · Перелік даних експорту та перелік об’єктів видалення розвиваються окремо

**P2 · Питання** · [До реєстру](#issues)

**Доказ.** [PrivacyDataRequestService.cs L72](../../src/backend/Modules/Identity/LangLab.Identity.Application/Privacy/PrivacyDataRequestService.cs#L72) збирає секції через учасників. [ContentDataRetentionHandler.cs L112](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Retention/ContentDataRetentionHandler.cs#L112) включає шість груп даних, зокрема словник і практику. Є окремі набори [ContentDbContext.cs L850](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs#L850) і [ContentDbContext.cs L829](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs#L829). [AiDataRetentionHandler.cs L118](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Retention/AiDataRetentionHandler.cs#L118) формує власну секцію. Фоновий цикл [DataRetentionCoordinator.cs L21](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Retention/DataRetentionCoordinator.cs#L21) має інше призначення, а [BillingDataRetentionHandler.cs L78](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Retention/BillingDataRetentionHandler.cs#L78) знеособлює документи.

**Потрібне рішення.** Не кожен технічний журнал має бути включений до експорту або фізично видалений. Потрібна явна матриця призначень для полів, вкладених JSON, бінарних даних, записів з email замість userId і даних інших учасників. Оцінка юридичних зобов’язань до технічного аудиту не входить.

**Зміна й приймання.** Призначити власника кожній категорії. Вимагати для нової сутності рішення щодо експорту, видалення, строку й очищення. Тест із двома особами перевіряє повноту погодженого переліку та відсутність чужих контактів. Зіставити фактичну схему застосованих міграцій і конфігурацію EF з матрицею.

<a id="pro01"></a>
#### PRO01 · Звичайне читання профілю створює запис для невідомої мови

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [ProfileEndpoints.cs L16](../../src/backend/LangLab.Api/Endpoints/ProfileEndpoints.cs#L16) передає параметр запиту в [GetOrCreateProfileCommandHandler.cs L23](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/GetOrCreateProfileCommandHandler.cs#L23). Звідти на [GetOrCreateProfileCommandHandler.cs L32](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/GetOrCreateProfileCommandHandler.cs#L32) викликається FromTrusted і виконується запис. [CommonValueObjects.cs L47](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Domain/ValueObjects/CommonValueObjects.cs#L47) оминає правила конструктора Create на [CommonValueObjects.cs L35](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Domain/ValueObjects/CommonValueObjects.cs#L35). Для PATCH використовується реєстр [UpdateProfileCommandHandler.cs L41](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/UpdateProfileCommandHandler.cs#L41) і [ProfileUpdateValidator.cs L37](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/ProfileUpdateValidator.cs#L37). Індекс [IdentityDbContext.cs L171](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Persistence/IdentityDbContext.cs#L171) захищає унікальність, але не валідність коду.

**Відтворено.** У БД із тестовим підтвердженим користувачем виконано обробник читання з коротким значенням `bad code`. Отримано UserProfileDto й окремий збережений рядок UserLanguageProfile з цим значенням. HTTP-серіалізацію у досліді не використовували.

**Зміна.** Єдина нормалізація BCP-47 та перевірка підтримуваної мови для запитів читання й запису. Читання не створює профіль неявно. Якщо потрібне перше підключення, робити його явною ідемпотентною командою або під час підтвердженого вибору мови. Залежність Identity.Application → Content.Contracts обмежити адаптером реєстру чи перенести вибір у профіль учня.

**Приймання.** Невідомий, вимкнений і некоректний код не створюють рядків. Вибір двічі паралельно створює один. Отримання існуючої історії вимкненої мови має узгоджену поведінку. Перед новим обмеженням сформувати звіт про старі коди та дублікати після нормалізації.

<a id="team01"></a>
#### TEAM01 · У звіті команди поєднуються уроки з різних мов

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [GetTeamProgressQueryHandler.cs L29](../../src/backend/Modules/Content/LangLab.Content.Application/Teams/GetTeamProgressQueryHandler.cs#L29) передає мову команди. [EfTeamRepository.cs L122](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L122) фільтрує XP за мовою. [EfTeamRepository.cs L126](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L126) читає уроки за особою, завершенням та часом без мови. [EfTeamRepository.cs L139](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L139) підраховує їх за періодом членства. Додатковий запит [EfLeaderboardRepository.cs L117](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Leaderboards/EfLeaderboardRepository.cs#L117) потребує окремого узгодження для змагань.

**Відтворено.** У тесті є команда з мовою fr і завершена позиція лише курсу es. Звіт GetTeamProgress показав один завершений урок. Вихідний набір цього досліду створено в сценарії offline з уроком модуля Draft. Це додаткова відмінність від публічної програми. Відсутність мовного предиката підтверджена безпосередньо запитом.

**Зміна.** Визначити значення показника «уроки команди». Якщо це навчання мовою команди, відбирати факти завершення з цільовою мовою на момент події. Якщо всі мови, це має бути окреме явно позначене поле. Винести підрахунок у споживчу проєкцію навчальних фактів.

**Приймання.** Повторити матрицю fr/es для двох повністю опублікованих курсів, потім для архівованого й зміненого курсу. Додати доєднання посеред періоду, вихід і повторний вступ. За мовного фільтра позамовний урок не збільшує лічильник.

<a id="team02"></a>
#### TEAM02 · Успіх призначення залежить від повного поточного дерева курсу

**P2 · Код** · [До реєстру](#issues)

**Доказ.** [EfTeamRepository.cs L106](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L106) перевіряє існування курсу. [EfTeamRepository.cs L156](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L156) формує набір усіх уроків курсу. [EfTeamRepository.cs L165](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L165) читає всі завершені позиції учасників. На [EfTeamRepository.cs L185](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Teams/EfTeamRepository.cs#L185) перевіряється повне входження множини. Вхідний nowUtc не задає межі в цьому підрахунку. Для особистого прогресу [GetCourseProgressQueryHandler.cs L20](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/GetCourseProgressQueryHandler.cs#L20) використовує видимі уроки.

**Наслідок.** Нова чернетка потенційно знижує командний відсоток уже завершеної програми. Результати до вступу можуть потрапляти до звіту. Потрібно відрізняти «учень вже знає курс» від «виконав завдання за період».

**Зміна й приймання.** Обрати динамічну видиму програму або фіксований releaseId призначення. Для результату за інтервалом врахувати момент призначення і членство. Додати тест із завершеним курсом, новою чернеткою, новим опублікованим уроком, простроченням та зміною складу групи. Перевірити узгоджені підписи в обох звітах.

### AI, резервування й взаємодія із практикою

<a id="ai01"></a>
#### AI01 · Кілька незавершених операцій витрачають одну залишкову суму

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [AgentRunner.cs L144](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs#L144) оцінює вартість. [EfAiRepository.cs L127](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L127) перевіряє ліміт, [AiQuota.cs L47](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/AiQuota.cs#L47) додає до SpentUsd тільки нову оцінку. [AiQuota.cs L54](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/AiQuota.cs#L54) резервує токени. У [UsageReservation.cs L12](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/UsageReservation.cs#L12) немає зарезервованої суми. Локальний семафор [EfAiRepository.cs L85](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L85) і rowversion [AiDbContext.cs L96](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs#L96) не додають відсутнього грошового факту.

**Відтворено.** В одному періоді одного користувача й агента з лімітом 10 000 токенів і 1,00 USD виконано два послідовні резерви по 100 токенів і 0,75 USD до будь-якого commit. Обидва повернули Reserved. Після підтвердження витрат рівно за оцінкою отримано 200 токенів і 1,50 USD. Для відтворення достатньо двох незавершених резервів, без одночасного виконання потоків.

**Зміна.** Власник бюджету зберігає суму резерву на спробі, облік reserved і spent на періоді. При рішенні враховувати вже зайняті кошти й токени. Затвердити поведінку, якщо фактична сума перевищує оцінку, та правило округлення. Обліковану вартість уже здійсненого виклику не губити.

**Приймання.** Перший резерв прийнято, другий очікує або відхилений через суму, після release першого він знову допустимий. Додати перевірку на двох DbContext, точну межу, зміну календарного місяця і фактичну вартість вище оцінки. Розширити [AiGatewayTests.cs L255](../../src/backend/Modules/Ai/LangLab.Ai.Tests/AiGatewayTests.cs#L255).

<a id="ai02"></a>
#### AI02 · Повторний commit резерву повторно списує гроші й токени

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [EfAiRepository.cs L198](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L198) завантажує рядок, на [EfAiRepository.cs L213](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L213) виконує Commit без обов’язкового переходу з Reserved. [UsageReservation.cs L45](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/UsageReservation.cs#L45) виставляє кінцевий стан. [AiQuota.cs L62](../../src/backend/Modules/Ai/LangLab.Ai.Domain/Entities/AiQuota.cs#L62) обмежує зниження резерву нулем, але додає фактичну витрату. Схожий ризик має Release на [EfAiRepository.cs L244](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L244).

**Відтворено.** Повторний виклик CommitReservationAsync для вже зарахованої фізичної спроби збільшив UsedTokens з 200 до 300, а SpentUsd з 1,50 до 2,25. Викликався публічний метод репозиторію. Повторний виклик через HTTP на нормальному успішному шляху не доведений.

**Зміна.** Дозволити один перехід Reserved → Committed, Failed або Released. Умовне оновлення за попереднім станом і коригування квоти виконувати разом. Повтор ідентичного результату повертає збережене значення. Інший результат після завершення спрямовується на звірку. Не звільняти частку іншої спроби.

**Приймання.** commit/commit, release/release, commit/release і release/commit у двох незалежних контекстах. Тільки один кінцевий перехід змінює підсумок. Перевірити збереження зарезервованих ресурсів сусідньої спроби.

<a id="ai03"></a>
#### AI03 · Повтор після Failed завершується SQL-конфліктом

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** [EfAiRepository.cs L96](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L96) обробляє Committed та Reserved. Для Failed або Released потік доходить до [EfAiRepository.cs L146](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L146) і намагається вставити новий рядок із тим самим ключем [AiDbContext.cs L111](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs#L111). Після DbUpdateException перевірка [EfAiRepository.cs L174](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L174) розпізнає тільки Committed і на [EfAiRepository.cs L178](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L178) повторно кидає виняток.

**Відтворено.** Reserve → Release з кінцевим Failed → очищення відстеження → повтор того самого userId і requestId за достатньої квоти. Перший дослід завершився DbUpdateException від SQL Server, індекс `IX_UsageReservations_UserId_RequestId`. Повторний діагностичний тест фіксував саме цей виняток. Випадок Released випливає з тієї самої гілки, перевірити окремо.

**Зміна.** Розділити логічний ключ команди і номер фізичної спроби. Для тих самих вхідних даних повертати попередній термінальний результат або починати наступну контрольовану спробу за затвердженим правилом. Обробка повторів має бути спільною для всіх викликів. Тимчасове створення нового id після збою у [SendMessageCommandHandler.cs L120](../../src/backend/Modules/Ai/LangLab.Ai.Application/Tutor/SendMessageCommandHandler.cs#L120) не вирішує проблему всього шлюзу.

**Приймання.** Кожен стан дає визначений бізнес-результат. Повтор після тайм-ауту, скасування і помилки схеми не виходить як необроблена помилка БД. Два повтори одночасно не започатковують двох оплат.

<a id="ai04"></a>
#### AI04 · Кеш відповіді може належати іншому агентові

**P1 · SQL** · [До реєстру](#issues)

**Доказ.** На [EfAiRepository.cs L84](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L84) ключ синхронізації містить агента і період, але пошук [EfAiRepository.cs L90](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L90) та унікальність [AiDbContext.cs L111](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs#L111) спираються на userId і requestId. [AgentRunner.cs L160](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs#L160) десеріалізує кеш у тип поточного виклику. Збіг призначення, схеми й змісту не є умовою відповіді репозиторію.

**Відтворено.** Після commit для tutor повтор ключа з агентом writing від того самого користувача дав IdempotentReplay і запис tutor з тестовим JSON. Відтворено на рівні сховища. На рівні конкретних функцій є префікси, тому наскрізне відображення чужої за змістом відповіді не стверджується. Обидва виклики належать одному тестовому користувачеві.

**Зміна.** Прив’язати логічний ключ до призначення, версії схеми та контрольного відбитка нормалізованих параметрів без запису тексту учня в журнали. Узгодити простір ключів із правилами повтору в наступному місяці. Зберігати здатність відтворювати попередній успішний результат за його версією.

**Приймання.** Той самий запит дає той самий результат без нової оплати. Інший агент, формат або зміст за тим самим ключем дає конфлікт чи окрему операцію за задокументованим контрактом. Розширити [AiGatewayTests.cs L232](../../src/backend/Modules/Ai/LangLab.Ai.Tests/AiGatewayTests.cs#L232).

<a id="ai05"></a>
#### AI05 · Відмова між генерацією і створенням практики залишає сесію без зв’язку

**P1 · Ризик** · [До реєстру](#issues)

**Доказ.** [StartPrivateSessionCommandHandler.cs L39](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/StartPrivateSessionCommandHandler.cs#L39) перевіряє вже збережений StartedSessionId. Команда [PrivatePracticeContracts.cs L19](../../src/backend/Modules/Content/LangLab.Content.Contracts/PrivatePracticeContracts.cs#L19) передає користувача, мову, режим та елементи. [PrivatePracticeSessionLauncher.cs L12](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Exercises/PrivatePracticeSessionLauncher.cs#L12) передає їх у Content. [CreatePrivateSessionFromSpecsCommandHandler.cs L79](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/CreatePrivateSessionFromSpecsCommandHandler.cs#L79) зберігає сесію до повернення в [StartPrivateSessionCommandHandler.cs L75](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/StartPrivateSessionCommandHandler.cs#L75), де окремо фіксується посилання у Ai.

**Наслідок.** Втрата відповіді чи збій другого commit дозволяють запустити нову сесію для того самого наміру. Наявний інтерфейс приховує дві незалежні транзакції. Злиття навчальної практики з життєвим циклом зовнішньої моделі посилить зв’язність.

**Зміна.** Джерело формує стабільний launchId до виклику. У Content ключ старту унікальний у межах відповідного користувача й джерела. Відновлення в Ai може повторити запит і отримати чинний id. Новий свідомий запуск отримує нову ідентичність.

**Приймання.** Імітувати розрив після commit Content, два одночасні старти, повтор після успіху і нову спробу того самого набору. На один ключ припадає один sessionId і один узгоджений комплект вправ.

<a id="ai06"></a>
#### AI06 · Генератор створює нове завдання з уже зайнятим ключем

**P1 · Ризик** · [До реєстру](#issues)

**Доказ.** [GenerateExerciseSetCommandHandler.cs L99](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/GenerateExerciseSetCommandHandler.cs#L99) обрізає requestId. Гілка повтору [GenerateExerciseSetCommandHandler.cs L108](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/GenerateExerciseSetCommandHandler.cs#L108) повертає лише завершену роботу. [GenerateExerciseSetCommandHandler.cs L126](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/GenerateExerciseSetCommandHandler.cs#L126) додає нову. Унікальний індекс [AiDbContext.cs L257](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs#L257) охоплює всі стани. На [GenerateExerciseSetCommandHandler.cs L148](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/GenerateExerciseSetCommandHandler.cs#L148) додається префікс до id, для якого існує обмеження [AiDbContext.cs L105](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs#L105). Це інша таблиця й інший сценарій, ніж AI03.

**Зміна.** Розглянути всі стани роботи до створення. Для активної повертати посилання на очікування, для невдалої — явну політику повтору. Генерувати обмежений за довжиною внутрішній ідентифікатор без мовчазного обрізання клієнтських ключів.

**Приймання.** Виконати два старти до завершення першого, повтор після Failed, запит із максимальною довжиною id і два різні ключі з однаковим початком. Перевірити на реляційній БД окремо кількість GenerationJobs, UsageReservations та наборів.

<a id="ai07"></a>
#### AI07 · Незавершений резерв і очищення історії мають різні правила

**P2 · Ризик** · [До реєстру](#issues)

**Доказ.** [AgentRunner.cs L314](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs#L314) обробляє скасування, [AgentRunner.cs L412](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs#L412) фіксує успішне виконання. Завершення процесу після резерву не гарантує виконання жодної з цих гілок. [EfAiRepository.cs L106](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/EfAiRepository.cs#L106) повертає InProgressDuplicate для Reserved. [AiDataRetentionHandler.cs L98](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Retention/AiDataRetentionHandler.cs#L98) відбирає старі резерви за віком без ознаки завершення.

**Зміна.** Увести термін оренди виконання та окремий сценарій звірки з невідомим результатом. Спершу відновити облік, далі застосовувати політику очищення історії. Для невідомого платного виклику не запускати автоматично другу платну спробу.

**Приймання.** Зупинити тестового виконавця між резервом і підтвердженням. Після рестарту перевірити видимий статус, відновлення квоти, контрольований повтор і відсутність резервів без власника. Перевірити часову межу періоду.

### Операційні функції та фонові процеси

<a id="ops01"></a>
#### OPS01 · Команда повтору позначає роботу успішною без запуску виконавця

**P1 · Код** · [До реєстру](#issues)

**Доказ.** [AdminSystemOpsEndpoints.cs L37](../../src/backend/LangLab.Api/Endpoints/AdminSystemOpsEndpoints.cs#L37) приймає retry. [RetryJobCommandHandler.cs L25](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/RetryJobCommandHandler.cs#L25) перевіряє попередній успіх, [RetryJobCommandHandler.cs L34](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/RetryJobCommandHandler.cs#L34) викликає MarkRetried. [SystemJobRun.cs L45](../../src/backend/Modules/Identity/LangLab.Identity.Domain/Entities/SystemJobRun.cs#L45) збільшує Attempt, записує Succeeded, очищає помилку й виставляє час завершення. Далі зберігаються аудит і рядок. У перевіреному шляху немає запуску потрібної роботи. [AccountSecurityAndSystemOperationsTests.cs L232](../../src/backend/Modules/Identity/LangLab.Identity.Tests/AccountSecurityAndSystemOperationsTests.cs#L232) очікує негайний Succeeded.

**Наслідок.** Оператор отримує хибне підтвердження. Подальші спроби стають no-op. Зелений тест у цьому місці закріплює слабкий контракт.

**Зміна.** Якщо екран демонстраційний, чітко позначити його й обмежити тестовим середовищем. Для реальної операції створити запит на виконання з BusinessKey та AttemptId. Лише виконавець може підтвердити завершення. Якщо роботу не підтримано, повідомляти це без зміни попереднього результату.

**Приймання.** Queued → Running → Succeeded або Failed з фактом виклику тестового виконавця. Дві одночасні команди дають одну активну роботу. Відмова постановки в чергу не змінює Failed на Succeeded. Повтор успішного ключа залишається no-op.

<a id="ops02"></a>
#### OPS02 · Перегляд операцій створює демонстраційні дані, частина перемикачів не має споживачів

**P2 · Код** · [До реєстру](#issues)

**Доказ.** [ListSystemJobsCommandHandler.cs L10](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/ListSystemJobsCommandHandler.cs#L10), [ListSettingsCommandHandler.cs L11](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/ListSettingsCommandHandler.cs#L11) і [ListFeatureFlagsCommandHandler.cs L11](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/ListFeatureFlagsCommandHandler.cs#L11) запускають [SystemDefaults.cs L14](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/SystemDefaults.cs#L14). За порожніх таблиць [SystemDefaults.cs L45](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/SystemDefaults.cs#L45) записує демонстраційні запуски, зокрема помилку відправлення нагадування. Серед налаштувань є добовий бюджет AI, тоді як [AgentRunner.cs L146](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs#L146) передає місячні параметри з options. Окремі прапорці OIDC читаються у [GetProvidersStatusQueryHandler.cs L8](../../src/backend/Modules/Identity/LangLab.Identity.Application/Security/ExternalLogin/GetProvidersStatusQueryHandler.cs#L8). Для ключів offline.pwa_sync.enabled і ai.rag.multi_step_workflows у перевіреному бекенді не знайдено явних споживачів за цими назвами.

**Зміна.** Перенести демонстраційні записи до окремого seed-профілю. Відділити технічні налаштування хоста від продуктового параметра модуля. Для кожного перемикача задокументувати читача, точку оновлення, фактичне значення, джерело та затримку. За відсутності читача прибрати можливість редагування або позначити як заплановану функцію.

**Приймання.** Перший GET на порожній робочій БД не породжує фіктивних робіт. Зміна підтриманого параметра змінює відповідний контрольований сценарій, зберігає аудит та працює на другому хості.

<a id="ops03"></a>
#### OPS03 · Нагадування та листи можуть бути доставлені повторно

**P1 · Ризик** · [До реєстру](#issues)

**Доказ.** [ReminderDispatchHostedService.cs L81](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L81) спершу перевіряє наявність запису, на [ReminderDispatchHostedService.cs L90](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L90) надсилає лист, на [ReminderDispatchHostedService.cs L94](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L94) зберігає факт. [IdentityOutboxProcessor.cs L43](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Email/IdentityOutboxProcessor.cs#L43) перевіряє ProcessedMessages, [IdentityOutboxProcessor.cs L58](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Email/IdentityOutboxProcessor.cs#L58) викликає зовнішній sender, а [IdentityOutboxProcessor.cs L71](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Email/IdentityOutboxProcessor.cs#L71) виконує commit. Є вікно між прийомом листа постачальником і локальним підтвердженням.

**Зміна.** Винести правило підготовки нагадування із хоста. Заявляти роботу у сховищі за логічним ключем, застосувати оренду з відновленням і стабільний messageId. Якщо постачальник не підтримує дедуплікації, описати невизначений результат та керований повтор. Сама таблиця outbox не гарантує однократної доставки зовнішньому сервісу.

**Приймання.** Два виконавці з одним одержувачем і часом, аварія до надсилання, після прийому й до commit, відновлення простроченої оренди, помилка до вичерпання спроб. Окремо перевірити відписку до виконання. Зовнішня пошта під час аудиту не застосовувалась.

<a id="ops04"></a>
#### OPS04 · Нагадування біля півночі співвідноситься з датою перевірки

**P2 · Код** · [До реєстру](#issues)

**Доказ.** [ReminderDispatchHostedService.cs L60](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L60) обирає поточний локальний день тижня, [ReminderDispatchHostedService.cs L72](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L72) визначає мінімальну відстань на циферблаті, [ReminderDispatchHostedService.cs L79](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L79) фіксує поточну дату. Для 00:05 та 23:55 різниця на циферблаті становить 10 хвилин. У межі 15 хвилин можна потрапити по обидва боки півночі з різними ключами дати. На [ReminderDispatchHostedService.cs L80](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L80) використано DefaultLanguage.

**Зміна.** Спочатку обчислити конкретний запланований локальний момент, його дату, день тижня та локальну зону. Від цього моменту отримати незмінний ключ доставки. Визначити правило відсутнього та повторного часу при зміні годинника. Перевірити, чи нагадування належить особі або конкретній навчальній мові.

**Приймання.** Табличний тест на годиннику для 23:55, 00:05, 00:15, одного вибраного дня, сусідніх дозволених днів і двох переходів літнього часу. На один запланований момент створюється один логічний запис. Це висновок з арифметики коду, реальне подвійне надсилання не спостерігалося.

<a id="method"></a>
## Метод, перевірки й межі висновків

Робоча копія на `6c8422d`. Область інвентаризації — наявні файли з `git ls-files -co --exclude-standard src/backend tests/architecture tests/Directory.Build.props tests/Directory.Packages.props`. 1 156 шляхів, з них 990 C# — 847 основних файлів з 65 625 фізичними рядками, 62 тестові та 81 файл у групі міграцій і моделей. 28 проєктів, з них 6 тестових. Контрольна сума `cabf1e33b95d7e0a` збігається з попереднім реєстром. Це перші 16 символів SHA-256 від відсортованих рядків «відносний шлях з /, пробіл, SHA-256 вмісту, LF». Перевірено повторно після дослідів.

Усі групи коду включено в структурну перевірку. Вона охопила project references, джерела викликів через CodeGraph, конфігурацію EF, реалізації портів, місця запису, обробники повторів, поточні тести й історію змін. Для ризикованих сценаріїв вручну простежено обидві сторони межі, SQL-поведінку перевірено вибірково. У цьому документі немає твердження про формальну перевірку всіх можливих станів або про відсоток покриття.

### Збірка й наявні тести

Первинний запуск із кореня, SDK 11.0.101. Для поточної версії використовуйте [оновлені команди CI](backend-refactoring-plan.md#q1). Для TRX використовувався окремий каталог поза репозиторієм.

```powershell
dotnet build src/backend/LangLab.slnx -c Release --nologo -v:q
dotnet test src/backend/LangLab.slnx -c Release --no-build --filter "FullyQualifiedName!~MigrationsIntegrationTests" --logger trx
```

| Перевірка | Підсумок | Інтерпретація |
|---|---|---|
| Release у робочій копії | 0 помилок, 0 попереджень | Поточні вихідні файли компілюються. |
| Identity, Content, Ai, Billing | 24/24, 81/81, 67/67, 10/10 | Разом 182 модульні тести. |
| Архітектура | 18/18 | Правила посилань та структури виконано. |
| LangLab.Api.Tests без окремої міграційної перевірки | 25 успішних, 9 зупинилися на DockerUnavailableException, 1 пропущено | Docker Engine недоступний. Пропущено LiveProvider. |
| Увесь початковий тестовий запуск | 225 успішних, 9 невдалих через середовище, 1 пропущено, разом 235 | Початковий запуск завершився з ненульовим кодом. |
| Адаптований запуск SQL у тимчасовому проєкті | 10/10 | Вісім з дев’яти заблокованих сценаріїв, перевірка міграцій та ще один тест конфігурації Cosmos, який перетинається з початковим запуском. |
| Додаткові діагностичні досліди | 4 групи, окремі тимчасові БД з міграціями модулів | Вони фіксують поточну поведінку, включно з дефектами. Їх не додаємо до кількості пройдених регресійних тестів. |

Для повторного запуску у тимчасовій копії семи тестових файлів замінено запуск контейнера SQL Server на окремий LocalDB 17.0.4025.3 з новою БД на тест. Застосовано робочі збірки, міграції та штатні перевірки. Серед них [DeletionRecoveryTests.cs L43](../../src/backend/LangLab.Api.Tests/DeletionRecoveryTests.cs#L43), [KnowledgeRetrievalTests.cs L46](../../src/backend/LangLab.Api.Tests/KnowledgeRetrievalTests.cs#L46), [LexemeLookupTests.cs L20](../../src/backend/LangLab.Api.Tests/LexemeLookupTests.cs#L20), [ModuleReadModelTests.cs L23](../../src/backend/LangLab.Api.Tests/ModuleReadModelTests.cs#L23), [OnboardingPlacementTests.cs L19](../../src/backend/LangLab.Api.Tests/OnboardingPlacementTests.cs#L19), три тести [TranslationResolutionTests.cs L73](../../src/backend/LangLab.Api.Tests/TranslationResolutionTests.cs#L73) та [MigrationsIntegrationTests.cs L26](../../src/backend/LangLab.Api.Tests/MigrationsIntegrationTests.cs#L26). Тест конфігурації Cosmos не підтверджує з’єднання з живим сервісом. Тести в репозиторії не змінювалися. Екземпляр LocalDB зупинено й вилучено після очищення тимчасових БД.

**Що ще потрібно перевірити.** Стандартний прогін у Testcontainers з SQL Server 2022, інтеграція кешу мовлення з Azurite на [SpeechAudioCacheTests.cs L91](../../src/backend/LangLab.Api.Tests/SpeechAudioCacheTests.cs#L91), живий перекладач, реальна оплата і повернення через sandbox провайдера, SMTP з відмовою після прийому, зовнішній векторний індекс і розгорнуті кілька реплік API. У цьому аудиті використано контрольовані підміни без зовнішніх платежів і фактичних листів. Перш ніж змінювати семантику реального webhook, зафіксувати підтримувану версію подій і зіставити з прикладами від постачальника.

<a id="tests"></a>
## Як перетворити спостереження на постійні тести

### Мінімальні реляційні фікстури

| Набір | Підготовка, дія й межа спостереження | Контроль після виправлення |
|---|---|---|
| PaidEvents | Створити BillingDbContext через міграції. Використати EfBillingRepository, керований IClock, StripePaymentGateway із локальним HTTP-адаптером і підписаними подіями, PaymentSettlement і PaymentWebhookHandler. Порт IUserBillingPlanSync записує кількість викликів, останнє значення та може одноразово завершитися помилкою. Дві сесії одного користувача розділити хвилиною. | Відновити відмову обробника та перевірити SQL із нового контексту. Додати наступний рівень тесту з реальним приймачем Identity. |
| Learning | ContentDbContext із курсом es/A1. Модулі A Published та B Draft. Обидва мають по уроку Published. Той самий lessonId перевірити через GetPublishedLesson, GetCourseManifest, GetLessonCheckInfo і ReadLessonsForIndex. Створити команду fr, її власника та окремого учасника. Викликати видалення з одним requestId двічі. | Порівняти множини id, позицію, підсумок, XP, інтервали активності, контакти в результаті GetTeamProgress та вміст квитанції. Кожен підсценарій перенести в незалежну фікстуру. |
| Budget | AiDbContext, EfAiRepository, період 2026-12, одна особа, tutor, сума 1,00, 10 000 токенів. Зарезервувати 100/0,75 двічі. Підтвердити обидві фактичні суми, повторити перший commit. Виконати переадресований ключ writing. Для окремого агента за достатньої квоти записати Failed та повторити. | Перевірити ReservedTokens, UsedTokens, SpentUsd, стан кожного рядка, помилку без винятку SQL та кількість викликів постачальника. Окремо видалити користувача з наявним AgentWorkflowRun. |
| Profile | IdentityDbContext, тестовий підтверджений користувач, ProfileRepository, два незалежні MemoryCache та два UserEntitlementChecker. Зчитати невалідну цільову мову. Прогріти кеш B, змінити план через UserBillingPlanSyncService на A, перевірити A, B та SQL. | Нуль мутацій при помилці читання. Видимість плану у двох хостів вкладається в погоджений час. Перевірити також адміністративну зміну та видалення. |

### Контрольований тест гонки LRN01

Потрібні незалежні DbContext та два реальні обробники. У тесті використано впорядкування через подію SavingChanges. У постійному тесті краще застосувати асинхронний бар’єр з тайм-аутом і одноразовою активацією, щоб повтор транзакції не чекав самого себе.

1. Створити два різні видимі уроки однієї мови, одного учня, нульову статистику на мову. Поріг добової мети — 15 хвилин. У кожної дії свій EventId, тривалість 60 секунд.
2. Обробник A доходить до першого збереження після розрахунку підсумку. Призупинити його до першого SQL-запису. Зафіксувати цю точку сигналом для B.
3. Обробник B завершує інший урок й успішно зберігається. Зняти бар’єр A, дочекатися завершення обох команд і їхніх можливих повторів.
4. Новим читанням перевірити два завершення, дві транзакції завершення, суму 40 XP, дві активності та узгоджені підсумки 40 XP, два уроки і 120 секунд. Для реалізації з блокуванням замінити бар’єр на виклики з обмеженням часу, перевірити реальну серіалізацію.
5. Негативний контроль — виконати обидві дії з однією ідентичністю й тим самим уроком. Має бути один логічний результат. Далі змінити лише дату, лише мову та лише версію спроби.

### Контрольні точки відмови

| Послідовність | Де перервати | Що вимірювати після повтору |
|---|---|---|
| Подія → оплата → повідомлення → права | До і після обох commit, після обробки отримувачем і до підтвердження | Одна фінансова операція, узгоджені джерела права, нуль неідентифікованих змін. |
| Оцінка → інтервал → помилка | Після фіксації спроби, до оновлення картки помилки | Одна спроба, один новий інтервал, узгоджене поле активності помилки. |
| AI-генерація → практика → зв’язок | Після commit сесії Content до зміни GenerationJob | Одна сесія для launchId навіть після рестарту. |
| Випуск → кеш → пошук | Після зміни SQL до інвалідації, після SQL-індексу до оновлення вектора | У відкликаного release немає чинної видачі. Відновлення з останнього успішного маркера. |
| Видалення → квитанції → підсумок | Після кожного учасника та перед завершенням координатора | Стабільні лічильники, усі погоджені категорії охоплено, читачі іншого користувача не повертають старий контакт. |
| Лист → прийом → локальне підтвердження | Після прийому до оновлення локального журналу | Повтор за тим самим messageId або явний стан невизначеності. |

<a id="rollout"></a>
## План змін, відновлення даних і відкат

### Стан першого етапу · 14 грудня 2026

Реалізацію розпочато з `14fee7f`. Картки вище описують вихідні дефекти на час аудиту. Для актуального коду див. [приймання події](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs), [застосування до угоди та рахунку](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookProcessor.cs), [регресійні перевірки](../../src/backend/Modules/Billing/LangLab.Billing.Tests/PaymentWebhookReconciliationTests.cs) та [перевірки SQL Server](../../src/backend/LangLab.Api.Tests/BillingWebhookSqlTests.cs).

| Картка | Реалізовано | Залишилося |
|---|---|---|
| [PAY01](#pay01) | Точний збіг з одним вихідним рахунком, перевірка суми, валюти, провайдера й пов’язаної підписки. Часткове повернення чекає звірки без списання всієї суми. | Вести реєстр коригувань за ідентифікатором повернення, окремо узгодити ПДВ і правила часткового повернення. |
| [PAY04](#pay04) | Прибрано вибір останньої угоди за клієнтом. Додано унікальні ключі в межах провайдера й перевірку стану та періоду. Повторна доставка дозволяє зіставити подію після checkout. | Автоматизувати звірку пропущених повідомлень і перевірку актуального стану в провайдера. |
| [PAY02](#pay02), [PAY03](#pay03) | Реалізовано транзакційні Outbox та Inbox, відновлення після збою, версію тарифу на користувача й перевірку кількох активних підписок. | Узгодити пріоритет ручного тарифу, перерахунок після закінчення пільгового періоду та інвалідацію кешу на інших репліках за [PAY07](#pay07). |

**Експлуатація.** `PendingReconciliation` означає, що обробник прийняв повідомлення, а зміни в рахунках та угодах не застосував. HTTP 200 не ініціює автоматичної повторної доставки. Відбирати незакриті квитанції у `billing.WebhookEvents` за статусом, знаходити оригінал у провайдера за `ExternalEventId`, звіряти посилання й повторно надсилати через провайдера після усунення причини. Повтор потребує нового чинного підпису й того самого тіла події. У БД зберігається SHA-256 тіла без повного JSON. Якщо змінено вміст, потрібен окремий розбір. Для часткових сум повтор до реалізації обліку коригувань залишиться незастосованим. `PendingPlanSync` означає, що Billing уже зафіксував операцію. Повтор викликає лише синхронізацію поточного стану угоди. Одержувач може отримати її повторно, якщо відповідь втрачена до запису підтвердження. Див. [доставку подій Stripe](https://docs.stripe.com/webhooks#event-delivery-behaviors), [формат Charge](https://docs.stripe.com/api/charges/object) та [зв’язок рахунку з підпискою](https://docs.stripe.com/changelog/basil/2025-03-31/adds-new-parent-field-to-invoicing-objects).

**Розгортання.** До оновлення коду застосувати [міграцію Billing](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/Migrations/20261214110411_ReconcileBillingWebhooks.cs). При помилці 51001 перевірити дублікати пар Provider з ExternalSubscriptionId або непорожнім CheckoutSessionId. Звірити їх з провайдером до повторного запуску. Під час перемикання виключити обробку нових доставок старою версією. Блокування всередині SQL Server під час запису чи створення індексів можливі. Для відкату спершу зупинити приймання подій та закрити незавершені квитанції. Помилка 51002 запобігає втраті зв’язку з незавершеними подіями. Не видаляти їх для обходу перевірки.

### Доставка тарифу з Billing в Identity · 14 грудня 2026

Цей крок продовжує `8ce2e67`. [BillingPlanState](../../src/backend/Modules/Billing/LangLab.Billing.Domain/Entities/BillingPlanState.cs) представляє рішення щодо всіх угод одного користувача. [Репозиторій](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/EfBillingRepository.cs) читає поточну версію перед розрахунком. Зміни угоди, фінансові документи, квитанція webhook за наявності, наступна версія та повідомлення `billing.plan-changed.v1` записуються одним SaveChanges. Для webhook ключ повідомлення збігається з ID квитанції. Для локальних checkout та повернення ключ генерується в команді. Якщо два записи прочитали однакову версію, один перемагає за оптимістичною перевіркою чи унікальним ключем, інший отримує конфлікт. Після конфлікту всю команду потрібно виконати з актуальними даними.

**Прийняте правило.** На момент зміни враховуються Active, Trialing та PastDue з чинним пільговим періодом. Серед них Team має пріоритет над Premium, без відповідних угод результатом є Free. Це тимчасове продуктове рішення. Ручні винятки адміністратора ще не мають окремого джерела. Сама лише зміна часу не запускає перерахунок. В Identity надходить повний результат із версією та ID угоди, яка викликала зміну. Такий формат дозволяє застосувати версію 3 перед версією 2 без відтворення проміжних станів.

| Точка відмови | Поведінка й відновлення |
|---|---|
| До commit у Billing | Немає часткового запису чи виклику Identity. Повторити команду або webhook з початковим ключем. |
| Після commit Billing, до Identity | [Диспетчер](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Outbox/BillingPlanDispatcher.cs) виконує першу спробу після запису. Якщо процес завершився, роботу підбере [фоновий обробник](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Outbox/BillingPlanWorker.cs). Повторювати платіж не потрібно. |
| Одночасне отримання чи запізнення | [Identity](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Security/UserBillingPlanSyncService.cs) зберігає `Users.BillingPlanRevision` разом із тарифом і квитанцією `ProcessedMessages(MessageId, HandlerName)`. Застаріла версія отримує квитанцію без зміни тарифу. За конфлікту обробник перевіряє наявність уже зафіксованої квитанції. |
| Після commit Identity, до підтвердження | Повтор знаходить Inbox і знову очищає локальний кеш. Billing зберігає підтвердження повідомлення і статус webhook разом. Доставка може відбутися кілька разів. Зміна тарифу за однією версією фіксується щонайбільше один раз. |
| Відсутній або видалений користувач, некоректний формат | Повідомлення з `RequiresReview=1` залишається непідтвердженим. Воно не займає місце в наступних пакетах автоматичного повтору. Для коректного ID відновити зв’язок з обліковим записом і повернути конкретне повідомлення в чергу після перевірки. Видалений обліковий запис автоматично не відновлювати. |

**Режим роботи.** Перший запуск відразу після старту API, далі кожні 10 секунд, до 32 готових повідомлень і 32 старих квитанцій за один прохід. Повтор після тимчасового збою починається з 5 секунд, затримка подвоюється до 900 секунд із додатковими 0–4 секундами. Кожне повідомлення обробляється в окремій області DI. Кілька реплік можуть одночасно прочитати один запис. У координації немає прикладних чи розподілених блокувань. За нуля активних реплік обробка продовжиться з наступним запуском API. Для незалежного від запитів строку доставки потрібен постійний виконавець або зовнішній розклад.

**Стан для клієнта.** GET підписки повертає `planSyncPending` для останнього рішення. Після невдалої доставки webhook повертає `PendingPlanSync`. Нові спроби використовують збережене повідомлення. Для старих квитанцій без Outbox обробник обчислює поточний тариф заново. Квитанція без достовірного зв’язку з угодою переходить у `PendingReconciliation`. Старі операції без квитанції або зі старим хибним статусом Processed автоматично не відтворюються.

**Операційна перевірка.** Перший запит показує чергу без вмісту повідомлень. Другий порівнює версії в обох модулях однієї БД. Розбіжність під час доставки очікувана. Розбіжність після підтвердження потребує перевірки журналу, ручних змін та стану користувача.

```sql
SELECT Id, OccurredAtUtc, RetryCount, NextAttemptUtc, RequiresReview, Error
FROM billing.OutboxMessages
WHERE Type = N'billing.plan-changed.v1' AND ProcessedAtUtc IS NULL
ORDER BY OccurredAtUtc, Id

SELECT s.UserId, s.Revision, u.BillingPlanRevision, s.LatestMessageId, m.ProcessedAtUtc
FROM billing.PlanStates AS s
LEFT JOIN [identity].Users AS u ON u.Id = s.UserId
LEFT JOIN billing.OutboxMessages AS m ON m.Id = s.LatestMessageId
WHERE u.Id IS NULL OR s.Revision <> u.BillingPlanRevision
```

**Звірка старих оплат.** До перемикання зберегти список користувачів із підтвердженими угодами та відмінним тарифом без версії доставки. Запит після встановлення схем нижче призначений для читання в межах однієї БД. Він не доводить помилку сам собою. Для кожної розбіжності перевірити поточний стан у провайдера, ручне призначення, оплату та повернення. Для старого `PendingPlanSync` дати обробнику відновити доставку. Якщо квитанції немає, потрібна окрема контрольована команда перерахунку з новою версією через звичайний Outbox. Не імітувати оформлення замовлення, повторно не виставляти рахунок і не виправляти `Users.PlanCode` без журналу.

```sql
WITH Eligible AS (
    SELECT UserId,
           CASE WHEN MAX(CASE WHEN PlanCode = N'team' THEN 1 ELSE 0 END) = 1
                THEN N'team' ELSE N'premium' END AS ExpectedPlan
    FROM billing.Subscriptions
    WHERE PlanCode IN (N'premium', N'team')
      AND (Status IN (N'Active', N'Trialing')
        OR (Status = N'PastDue' AND GracePeriodEndUtc > SYSDATETIMEOFFSET()))
    GROUP BY UserId
)
SELECT e.UserId, e.ExpectedPlan, u.PlanCode, u.Status
FROM Eligible AS e
LEFT JOIN [identity].Users AS u ON u.Id = e.UserId
LEFT JOIN billing.PlanStates AS s ON s.UserId = e.UserId
WHERE s.UserId IS NULL AND (u.Id IS NULL OR u.PlanCode <> e.ExpectedPlan)
```

**Розгортання і відкат.** Застосувати [міграцію Identity](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Persistence/Migrations/20261214112120_BillingPlanInbox.cs) і [міграцію Billing](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/Migrations/20261214112113_BillingPlanOutbox.cs) перед запуском нових обробників. На час перемикання виключити паралельний запис старим прямим шляхом. Відкат схеми безпечний до першої доставки й створення версій. Після цього помилки 51003 та 51004 захищають історію. При аварії зупинити нові записи, зберегти обидві схеми, перевірити чергу й версії, виправити код та відновити доставку. Не скидати лічильники й не видаляти квитанції. [Інтеграційні тести](../../src/backend/LangLab.Api.Tests/BillingWebhookSqlTests.Delivery.cs) перевіряють ці переходи на SQL Server.

<a id="implementation"></a>
### Стан реалізації 36 карток · 14 грудня 2026

Гілка `codex/refactoring`, старт змін від `14fee7f`. Попередня гілка `codex/billing-webhook-reconciliation` включена повністю. Початковий аудит і перші два звіти вище описують попередній стан. Таблиці нижче фіксують зміни коду, прийняті рішення та межі перевірок на цій гілці. Для закриття картки в робочому середовищі залишаються критерії з її розділу, включно з перевіркою старих даних.

#### Рішення щодо відповідальності модулів і конкурентних записів

Billing обчислює комерційний тариф. Identity зберігає останню прийняту редакцію, ручну пільгу й ролі та приймає рішення про доступ. Content володіє публікацією, навчальною історією й членством. Ai звіряє результати пошуку через контракт Content. Кожен модуль підтверджує свою частину видалення окремою квитанцією. Між модулями немає спільної транзакції. Збій між підтвердженнями допускає повтор.

Для нових конкурентних записів застосовано унікальні ключі, умовні оновлення, версії рядків та повтори з обмеженням. У прийнятті запрошення вилучено `Serializable`. Повторне використання останнього місця відхиляється за версією команди. Для резервів Ai, аудиту перекладу та видалення прибрано явні блокування. SQL Server керує блокуваннями всередині транзакцій. Після об’єднання гілок генерація перекладу та аудіо використовує короткі записи спроб із перевіркою власника. `CacheGenerationLock` видалено. Для оновлення ключа Azure використано `Interlocked.CompareExchange`. Формальної гарантії lock-free для системи загалом немає.

**EF Core 11.** Для всіх чотирьох контекстів конфігурації сутностей винесено в 107 конкретних класів `IEntityTypeConfiguration<T>`, включно зі спільними конфігураціями Outbox, ProcessedMessage і DeletionReceipt. Реєстрація явна через `ApplyConfiguration`. Приклад є у [LessonConfiguration](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/Configurations/LessonConfiguration.cs). Окремий [архітектурний тест](../../tests/architecture/LangLab.ArchitectureTests/EntityConfigurationTests.cs) порівнює множини типів сутностей і конфігурацій та перевіряє відповідність SQL-моделі знімку міграцій. Перенесення початкових 104 конфігурацій у `c29fff3` не змінює схему. Для ролей, результатів синхронізації, станів завдань, ідентифікаторів провайдерів, обмежень даних і повторів у змінених сценаріях є іменовані типи та константи. Зовнішні коди й фізичні назви збережено.

#### Платежі та доступ

| Картка | Поведінка в гілці | Межа перевірки або дія при розгортанні |
|---|---|---|
| PAY01 | Точний платіж, валюта і сума. Проводиться різниця накопичених повернень. Повернення всієї суми враховує залишок податку. | Перевірити давні кредитні документи за вихідним платежем. Джерело контракту — [Stripe charge.refunded](https://docs.stripe.com/api/events/types#event_types-charge.refunded). |
| PAY02 | Зміна угоди та Outbox зберігаються разом. Identity підтверджує Inbox і нову редакцію разом. Для `PendingPlanSync` працює воркер Outbox. Для `PendingReconciliation` окремий воркер читає подію зі Stripe за ідентифікатором квитанції. | Для старих записів без Outbox потрібна звірка. У старих квитанцій немає окремого відбитка об’єкта, перевіряються ідентифікатор і тип відповіді Stripe. |
| PAY03 | Порядок пріоритету чинних прав — Team, Premium, Free. Окремий ручний доступ може підвищити тариф. Встановлення Free прибирає ручну пільгу. | Старий виклик без дати завершення зберігає безстрокову поведінку. Тимчасова пільга має причину та строк. Старі ручні рішення потребують підтвердження джерела. |
| PAY04 | Невідомий зовнішній ключ не підміняється останньою підпискою. [Воркер звірки](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Outbox/WebhookReconciliationWorker.cs) повторює обробку після прив’язки Checkout. Для нових подій звіряється SHA-256 від `data.object` з відсортованими ключами. | Якщо дані змінилися, подія недоступна або 16 спроб вичерпано, перевірити `RequiresReview` у [звіті](../../src/backend/diagnostics/ConsistencyReport.sql). |
| PAY05 | Активна підписка має пріоритет перед незавершеним Checkout. [Намір](../../src/backend/Modules/Billing/LangLab.Billing.Domain/Entities/CheckoutIntent.cs) фіксується разом із підпискою до HTTP. Унікальний ключ у межах користувача та версія запису захищають конкурентні повтори. Підписана подія може прив’язати сесію раніше за відповідь Stripe. | [SQL-тести](../../src/backend/LangLab.Api.Tests/BillingWebhookSqlTests.Checkout.cs) і [перевірки відновлення](../../src/backend/LangLab.Api.Tests/BillingWebhookSqlTests.Reconciliation.cs) використовують локальний HTTP-адаптер. Перевірити в Sandbox з реальним endpoint та правом читання подій. |
| PAY06 | Для зовнішньої підписки потрібен портал і підтвердження провайдера. Видалення записує намір скасування. Воркер перевіряє власника перед скасуванням. | Після вичерпання спроб або за відсутності зв’язку потрібен розбір. Перевірено з тестовим провайдером. Контракт — [Stripe Subscriptions](https://docs.stripe.com/api/subscriptions?api-version=2024-06-20). |
| PAY07 | Репліки звіряють через Redis покоління кешу профілю й прав. Пізнє заповнення старого покоління не перезаписує нове. Втрата Redis веде до SQL. Платна дія через `CheckAsync` завжди перевіряє Identity SQL. | [Тест із Redis](../../src/backend/LangLab.Api.Tests/BillingWebhookSqlTests.Redis.cs) використовує два окремі L1. Якщо втрачено інвалідацію, відображення може відставати до 30 с. Строк пільги перевіряється й при читанні з кешу. `MaxPlanRevisionLag` показує максимальне відставання Identity від Billing на момент SQL-звіту. |
| PAY08 | Воркер завершує пільговий період без наступної події. Повтор збою оплати не подовжує вікно. DTO плану та перевірка використовують спільну матрицю прав. | Правила для вже створених команд після зниження тарифу та нові комерційні ліміти потребують продуктового рішення. Збережено наявні ліміти. |

#### Навчання, каталог і пошук

| Картка | Поведінка в гілці | Межа перевірки або дія при розгортанні |
|---|---|---|
| LRN01 | Єдиний запис прогресу використовує версії уроку й мовної статистики, повторює конфлікт із перечитуванням. | SQL-тест одночасно завершує два уроки та повторює один. Результат — два завершення, 360 секунд, одна денна нагорода. |
| LRN02 | Повтор завершення не додає час повторно. Є спільне обмеження часу при створенні та оновленні. | Команда `Learning` порівнює журнал із підсумками. Час без достовірного джерела лишається невідомим. |
| LRN03 | Пряме завершення, оновлення позиції та синхронізація використовують `LessonProgressWriter`. Прогрес, активність, нагороди та квитанція записуються разом. | Перевірити сумісність старих клієнтів при оновленні контракту. |
| LRN04 | Кожне скидання тренажера створює нове покоління. Клієнт передає `expectedGeneration` і час дії. Після скидання навіть пізніша дія зі старого покоління не змінить прогрес. | Для старих прямих запитів без покоління діє попередня перевірка часу. Стара офлайн-дія без покоління після скидання дістає конфлікт. Оновити клієнти й пакети. |
| LRN05 | Для `lesson_progress` IndexedDB зберігає локальний прогрес і дію в одній транзакції. Після втрати відповіді в чергу потрапляє та сама дія. Сервер зберігає квитанцію за користувачем і ключем, перевіряє вміст, редакцію уроку та покоління. | Точний повтор прийнятої дії дає `Duplicate`, повтор відхиленої повертає вихідну відмову. [SQL-тест](../../src/backend/LangLab.Api.Tests/MigrationsIntegrationTests.Learning.cs) також перевіряє ізоляцію поколінь у маніфестах різних учнів. |
| LRN06 | Версія картки FSRS захищає паралельні оцінки. Запис картки, переходу та зміни помилки виконується разом. Повтор повертає початковий перехід. Клієнт окремо повторює завершення сесії. | Перевірено відкат усіх чотирьох оцінок, збій виправлення помилки, конкуренцію та повтор після наступної оцінки. Для старих подій без стану результат не реконструюється. Формулу FSRS збережено. |
| PUB01 | Офлайн-пакет та джерело індексації враховують доступність курсу, модуля й уроку. | Після розгортання оновити видані пакети та виконати повну індексацію. |
| PUB02 | SHA-256 обчислюється за вмістом пакета без часу видачі. Числова версія є скороченою проєкцією хешу. | Для ідентичності використовувати повну контрольну суму. Числова версія не гарантує ані порядку, ані відсутності колізій. |
| PUB03 | Лексичний та векторний пошук перевіряють актуальну редакцію, видимість і хеш тексту через Content. Очищення відсутніх уроків виконується лише після повного обходу. | SQL-тест перевіряє зміну тексту до переіндексації й архівацію. [Тест ранжування](../../src/backend/LangLab.Api.Tests/KnowledgeRetrievalTests.cs) використовує тестовий каталог і векторний індекс. |
| PUB04 | Уроки й модулі з історією або публікацією архівуються зі збереженням прогресу. | Для вже фізично вилучених уроків потрібне окреме джерело історії. |
| PUB05 | Після commit змінюється спільне покоління каталогу в Redis. За помилки читання Redis використовується SQL. Переклад обирається за сутністю, полем і локаллю з базовою мовою курсу. Порядок сторінок завершується унікальним ID. | [Дві репліки з Redis і SQL Server](../../src/backend/LangLab.Api.Tests/MigrationsIntegrationTests.Catalog.cs) перевіряють список і slug, 21-й курс, модуль, 13-й урок, очищення перекладу та однакові назви. Узгодити `ConnectionStrings__Redis` і `CatalogCache__Prefix` для API та імпорту. Без Redis інвалідація локальна. |

#### Дані користувача і команди

| Картка | Поведінка в гілці | Межа перевірки або дія при розгортанні |
|---|---|---|
| DEL01 | Content очищає контакти й запрошення, статистику спільноти та пов’язані записи. Команда видаленого власника знеособлюється, історія інших учасників зберігається. | Автоматичне призначення нового власника відсутнє. Для старих завершених заявок знайти пропущені маркери v2. |
| DEL02 | Ai очищає зв’язки з батьківськими й дочірніми процесами, кроками, запитами і трасами. | Повтор підтверджується квитанцією та маркером поточної версії. Зовнішня телеметрія поза межами цієї БД. |
| DEL03 | Підтверджена заявка має стабільний ключ і окремі квитанції модулів. `Deletion` повторює відсутні кроки Ai і Content для завершеної заявки вже видаленого власника. | [Перевірка відновлення](../../src/backend/LangLab.Api.Tests/DeletionRecoveryTests.cs) обриває обробку після commit Ai. Старі запрошення за втраченою адресою та суперечливі маркери перевіряти окремо. |
| PRO01 | Читання не створює профіль. Для вимкненої мови доступна наявна історія. Конкурентний запис обробляє унікальне обмеження. | Перевірити дублікати після нормалізації та коди мов зі звіту. |
| TEAM01 | Мова курсу та період членства обмежують вибірку уроків і XP. Запрошення й останнє місце підтверджуються атомарно. | Історична мова визначається за поточним курсом. Зміни мови без знімка можуть змінити звіт. |
| TEAM02 | Призначення перевіряє мову та публікацію. Прогрес рахується за доступним деревом із моменту вступу та призначення. | Знаменник змінюється з публікацією. Фіксований склад курсу потребує окремої версії призначення. |

#### Резервування Ai і фонові процеси

| Картка | Поведінка в гілці | Межа перевірки або дія при розгортанні |
|---|---|---|
| AI01 | Резерв охоплює токени та оцінену вартість. Квота перевіряється за версією при паралельних запитах. | Фактичні витрати понад оцінку фіксуються повністю. Старі резерви з невідомою ціною потребують звірки. |
| AI02 | Лише один перехід до кінцевого стану змінює баланс. Знімається власний резерв операції. | SQL-тест використовує два контексти й перевіряє залишок сусідньої операції. |
| AI03 | Після Failed або Released старий ключ дає контрольований конфлікт. Для нової спроби потрібен новий ключ. | Клієнт має розрізняти повтор доставки й нову генерацію. |
| AI04 | Відбиток запиту враховує агента, промпт, схему, модель і вхід. | Старі записи без відбитка не підтверджують відповідність нового запиту. |
| AI05 | Ідентифікатор сесії практики стабільний для користувача, завдання й ключа. Повтор після втрати відповіді знаходить створену сесію. | Для нової практики із тим самим набором потрібен новий ключ. |
| AI06 | Після години очікування фоновий виконавець звіряє власника, агента і ключ `exgen` із резервом. Для `Committed` перевіряє збережену відповідь тим самим кодом, що й під час первинного запиту. Провайдер повторно не викликається. | [Тести відновлення](../../src/backend/LangLab.Api.Tests/GenerationRecoveryTests.cs) перевіряють двох виконавців, пошкоджений результат, активний і прострочений резерви. Завдання з частково записаним набором вправ виводить звіт. |
| AI07 | Прострочений резерв звільняється з перевіркою версії квоти та повторним читанням. Виконавець обходить сторінки за датою і ID, тому активні резерви на першій сторінці не блокують решту. Очищення зберігає оплачений результат до завершення відповідного завдання. | Перевірено повну першу сторінку нерозв’язаних резервів і очищення до та після відновлення. Для розбіжностей лічильників `Quota` звіряє тільки відкриті резерви. |
| OPS01 | Повтор підтримує доставку листа через справжню чергу. Стани Queued, Running, Succeeded і Failed відповідають виконанню. Непідтримуваний тип дає конфлікт. | Розширювати повтор лише для зареєстрованих виконавців. |
| OPS02 | GET більше не створює демонстраційних записів. Міграція додає відсутні перемикачі OIDC. | Перевірити наявні налаштування середовища й оновлення на другому хості. |
| OPS03 | Унікальний запис, версія оренди та стабільний Message-ID захищають двох виконавців. Перед відправленням повторно перевіряється підписка на нагадування. | Невідомий результат після початку відправлення отримує DeliveryUncertain. Перед ручним повтором звірити прийом у провайдера. SMTP не гарантує одноразової доставки. |
| OPS04 | Ключ містить заплановану локальну дату. Вікно охоплює перехід через північ. Для пропущеного місцевого часу береться наступний допустимий момент, для двозначного — перший. | Перевірено з контрольованим годинником. Під час оновлення часових зон перевіряти межі повторно. |

<a id="generation"></a>
#### Об’єднання гілок і продовження C7 · 14 грудня 2026

У `codex/refactoring` включено всі локальні й віддалені гілки на момент перевірки. Нові коміти `main` приєднано зі збереженням історії. Для `feature/a1-course-expansion` дерево `699fb7c` повністю збігається з деревом попереднього squash-коміту `6c8422d`. Тому додано лише відсутню історію цієї гілки. Із `backlog/design-references` надійшли 89 PNG. Після злиття відносно `a7cb715` файли поза `docs/design` не змінювалися до початку наступного рефакторингу.

- **Переклад і озвучення.** [GenerationWork](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Infrastructure/Persistence/GenerationWork.cs) записує хеш, ідентифікатор спроби та строк дії в окремі таблиці Ai та Content. Під час зовнішнього виклику база не тримає відкриту транзакцію для координації запитів. Публікація результату в SQL і видалення запису тієї самої спроби відбуваються разом. Інші запити перечитують результат із поступовим збільшенням інтервалу та підтримують скасування. Для перекладу строк спроби становить 20 хв, для озвучення 5 хв. Після аварії повтор можливий зі спливом цього строку. Дуже повільний провайдер може отримати другий запит. Файл з адресацією за вмістом записується умовно без перезапису.
- **Ліміти й оновлення ключів.** [TranslationAdmission](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Translation/TranslationAdmission.cs) перевіряє ліміт перед вставкою запису спроби та змінює редакцію провайдера в тій самій транзакції. [SpeechDelegationKeyCache](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Speech/SpeechDelegationKeyCache.cs) розділяє одне оновлення між запитами репліки. Скасування окремого очікування не припиняє оновлення для інших.
- **Міграції.** [GenerationRecoveryTests](../../src/backend/LangLab.Api.Tests/GenerationRecoveryTests.cs) перевіряють перехід з попередніх версій Ai та Content, збереження налаштувань, захист спроби від застарілого запису, очищення за строком і скасування очікування ключа. Перед зміною версії завершити старі запити генерації. Старі виконавці використовують інший спосіб координації. Для відкату спершу зупинити нових виконавців і звірити незавершені спроби.
- **Зв’язки уроків.** [SQL-тест C7](../../src/backend/LangLab.Api.Tests/MigrationsIntegrationTests.ExerciseLinks.cs) вимірює один запит читання для 24 уроків і нуль для порожнього набору. Додавання враховує незбережені зміни. За однакової позиції після конкурентних доповнень відтворюваний порядок дає ідентифікатор вправи.

#### Як перевірено і як розгорнути

- **Перевірка CLI 15 грудня 2026.** На новому ізольованому екземплярі SQL Server LocalDB 17 застосовано міграції чотирьох модулів. `LangLab.Recovery report` повернув один підсумок `BillingLag` з нульовим відставанням. `ContentImporter --dry-run` пройшов із порожнім каталогом. Цей прогін перевіряє запуск і конфігурацію команд. Відновлення заповнених записів та інвалідацію після змін перевірено окремими інтеграційними тестами.

- Після змін Checkout і звірки Stripe пройшли 342 тести Release на .NET 11. Команда `dotnet test src/backend/LangLab.slnx -c Release --no-restore --nologo` перевірила Billing (55), API (77), архітектуру (20), Content (88), Ai (69) й Identity (33). Пропущено зовнішній тест перекладу `LiveProvider_PersistsAndReusesTranslation`. Повторне отримання `invoice.paid` після прив’язки сесії перевірено і для квитанцій на попередній схемі, і для нових квитанцій. Відкат без даних дозволений, спроба втратити намір зупинена помилкою SQL `51007`.
- **Продовження 15 грудня 2026.** Після AI, Content, Learning, перевірок меж і засобу відновлення пройшли 358 тестів .NET 11 Release, з них 85 API, 28 архітектурних, 88 Content, 69 Ai, 55 Billing, 33 Identity. Пропущено один зовнішній тест перекладу. Для Content і Ai EF не виявив змін моделі поза міграціями. Згенеровано SQL переходу в обох напрямках. У 34 наборах Angular пройшли 75 тестів. Збірка має попередження про початковий пакет 699,87 кБ за бюджету 500 кБ.
- Перед розгортанням перевірте [контракт повтору Checkout і права Stripe](../integrations-and-local-stack.md#повтор-checkout-і-звірка-подій). Автоматична звірка охоплює прийняті події з квитанцією. Для подій, яких API взагалі не отримав, перевірте журнал доставки у Stripe.
- Для Ai, Billing, Content і Identity команда `dotnet ef migrations has-pending-model-changes` з відповідним проєктом Infrastructure і стартовим LangLab.Api підтвердила відсутність розбіжностей. [Інтеграційні тести міграцій і конкурентних записів](../../src/backend/LangLab.Api.Tests/MigrationsIntegrationTests.cs) запускалися на SQL Server 2022 у контейнері. Для PAY07 використовувався Redis 7. Повторний окремий прогін семи тестів, включно з відновленням видалення, Redis та міграціями, також пройшов. Робочу базу, зовнішні платежі та доставку пошти не зачіпали.
- До оновлення зробити резервну копію і перевірити перехід на копії попередньої робочої схеми. Зупинити старих виконавців запису. Перед запуском нових застосувати міграції за порядком кожного контексту. Усі репліки мають використовувати спільний Redis свого середовища через `ConnectionStrings:Redis`.

| Контекст | Міграції цієї гілки у порядку застосування |
|---|---|
| Identity | `BillingPlanInbox` → `ClaimOutboxEmailAndTrackRetries` → `SeparateManualPlanGrants` |
| Billing | `ReconcileBillingWebhooks` → `BillingPlanOutbox` → `TrackRefundTotalsAndSubscriptionDeadlines` → `PersistCheckoutIntentsAndWebhookRetries` |
| Content | `VersionLessonActionsAndLanguageStats` → `TrackSpeechGeneration` → `VersionTrainerAttemptsAndReviewCards` |
| Ai | `ReserveSpendAndBindRequestIdentity` → `TrackTranslationGenerationAndAdmission` → `IndexPendingExerciseJobs` |

Після міграцій виконати [ConsistencyReport.sql](../../src/backend/diagnostics/ConsistencyReport.sql) на базі зі всіма чотирма схемами. Запити лише читають дані. Звірити редакції тарифів, зв’язки платежів, повернення, незавершені скасування, XP, мовні профілі, резерви, давні видалення і доставку листів. Нульове відставання редакції не доводить коректності значення тарифу, тому звіт окремо порівнює його з угодами. Оцінити кожну розбіжність до виправлення. Перевірити повторну доставку, переіндексацію та оновлення пакетів на контрольному середовищі.

Оновлюйте API й Angular разом. Після появи даних з новими версіями тренажера або карток спроба відкату Content зупиняється помилкою SQL `51008`. Спільний Redis потрібний для міжреплікової інвалідації. Якщо запис інвалідації не вдався, попереднє покоління каталогу може залишатися видимим до завершення його 30-секундного строку.

При збої зупинити відповідних виконавців. Зберегти квитанції, ключі повтору, версії, фінансові документи та незавершені повідомлення. Після перших нових записів віддавати перевагу сумісному виправленню коду. Не відкочувати схему, якщо це знищить підтверджені факти, і не відновлювати видалені персональні дані. Підтвердження CI, прогін на копії попередньої робочої схеми та повна матриця відмов залишаються окремими перевірками.

### Послідовність робіт

За замовчуванням робити малі PR за одним інваріантом. Зміни у схемі виконувати окремо від перенесення папок. Кожна картка починається з негативного тесту, а закінчується вимірюваним результатом через звичайний вхід у систему.

| Черга | Картки та залежності | Зміст першого PR | Перевірка і відкат |
|---|---|---|---|
| 1 · обмежити ризик | PAY01, PAY04 | Прибрати зміну рахунку чи угоди за приблизним збігом, додати явний стан очікування звірки. Відділити імпорт невідомої події від її застосування. | Невідомий ключ не змінює даних. Якщо новий обробник потребує відкату, залишити неоднозначні події в черзі ручного розгляду. |
| 2 · закрити залишкові дані | DEL01, DEL02, DEL03 | Забезпечити безпечне читання команд після видалення. Додати першу версійовану категорію квитанцій. Окремо виправити workflow. | Перевірити стару і нову квитанції. Повертати попередній код лише зі збереженням заборони показу стертих даних. Не відновлювати видалені персональні дані при відкаті. |
| 3 · однозначна угода | PAY05, PAY03, PAY08 | Визначити поточну угоду, ручне джерело доступу й правила кількох активних договорів. Порівняти старий і новий розрахунок без зміни відповіді. | Розбіжності розібрані за категоріями. Зберігати докази попереднього рішення і версію нового розрахунку. |
| 4 · доставка доступу | PAY02, PAY07 після 3, PAY06 окремою гілкою | Додати outbox, inbox та повторне застосування за версією. Перенести одну подію checkout, далі скасування й оплату періоду. | Увімкнути один авторитетний шлях запису. При збої зупинити доставку зі збереженням черги. Не виконувати повторний checkout або refund. |
| 5 · цілісність навчання | LRN01, LRN02, LRN03, LRN06 | Стабільний ключ, захист статистики, нове єдине рішення завершення. Оцінювання вправ і SRS — двома незалежними кроками. | Тести гонок з БД до і після. Для відкату зберігати сумісний журнал. Не обнуляти лічильники й не нараховувати нагороди заднім числом автоматично. |
| 6 · видимість і пакети | PUB01, PUB02, PUB05, PUB03, PUB04 | Спочатку фільтр публікації та контрольна сума. Далі подія вилучення, звірка індексу й модель історії. | Збірка старого клієнта відкриває припустимий пакет. Новий індекс заповнюється поруч зі старим. Відкликані матеріали лишаються прихованими при відкаті. |
| 7 · протокол offline | LRN04 і LRN05 після 5 та 6 | Додати покоління спроби, версію дії та відповіді для повтору. Узгодити зі [змінами клієнта](frontend-refactoring-plan.md#off2). | Перевірити клієнти vN і vN−1, 101 дію з розбиттям 100+1 і розрив після першої сотні. Черга з невідомим результатом зберігається. |
| 8 · облік AI | AI01, AI02 → AI03, AI04, AI07 | Додати грошовий резерв, умовні кінцеві переходи та версію спроби. Зробити інвентаризацію незавершених викликів. | Не втратити підтверджені витрати. При відкаті призупинити прийом нових спроб у конфліктному періоді. Перед відновленням звірити резерви. |
| 9 · продукти й операції | AI05, AI06, TEAM01, TEAM02, PRO01, OPS01–OPS04 | Перші незалежні кроки — реальний статус retry, перевірка мови, звіти команд, стійкий ключ запуску практики. Перевірки відправлення робити на фіктивному sender. | Відкотити окремий адаптер без дублювання листів, сесій чи зовнішніх дій. Відновити сумісний формат DTO. |

Етапи 2, 5, 6 і 8 можна починати одночасно з першою за наявності ресурсів. Для OPS01 тимчасове відключення хибного успіху й для PRO01 валідацію на вході доцільно винести у самостійні ранні PR. Пріоритети залежать від ризику та зв’язків між змінами. Порядок релізів можна адаптувати.

### Виправлення вже накопичених даних

**Реалізовано 15 грудня 2026.** [Інструкція оператора](../../src/backend/diagnostics/README.md) описує звіт `report`, попередній розрахунок і застосування однієї перевіреної зміни за відбитком. [Тести на SQL Server](../../src/backend/LangLab.Api.Tests/MigrationsIntegrationTests.Recovery.cs) охоплюють навчальні підсумки, лічильники резервів AI, тариф через Outbox та Inbox і давні видалення. Перевірено повтор, відмову за зміни даних і заборону зниження підсумків за неповної історії. Дані робочих середовищ не змінювалися.

1. **Спершу звіт лише для читання.** Порівняти активні угоди з викладеним у профілі тарифом, незавершені checkout, документи без точного зовнішнього посилання, перевищені квоти, долю зарезервованих спроб, зведення статистики й залишкові категорії закритих видалень. Групувати за технічними id, не копіювати імена, листи чи тексти запитів у звіти.
2. **Визначити джерело відновлення.** Для платежів — звірений документ і стан угоди. Для XP — журнал з урахуванням типів подій і правил конкретної версії. Для профілю — внутрішня версія та реєстр мов. Для кешів — поточний опублікований знімок. Пропущені дії без достатніх фактів виділити окремо.
3. **Сформувати сухий прогін.** Кожен кандидат має причину, розраховану зміну, перевірку очікуваної версії та стабільний ключ виправлення. Невизначені повернення, старі інтервали і права з ручним винятком потребують окремої звірки. Утриматися від автоматичної масової зміни таких записів.
4. **Перевірити повторюваність.** На тестовій копії повтор запуску має нуль нових виправлень. Відмова посеред пакета не повторює змін попередньої частини. Операційні виправлення залишають журнал. Для видалення даних журнал містить мінімальні технічні підтвердження.
5. **Після ввімкнення** контролювати кількість невирішених подій та їхній вік, розбіжності між підпискою і правами, невідповідності журналу XP, вік незавершеного резерву, випадки пропущеної категорії видалення, відставання релізу індексу та чергу повтору завдань. Конкретні пороги затвердити після вимірювання звичайного навантаження.

### Критерії закриття плану

- У кожного факту один власник запису. Для публічних контрактів визначено версію, правила повтору й приклад конфлікту. Для операцій між базами чи контекстами визначено проміжну відповідь клієнту.
- Діагностичні приклади з SQL перенесено в постійні регресійні тести. Ризики або підтверджені й закриті, або відхилені тестом із вказаною підставою. Продуктові рішення зафіксовані в ADR, перевірені на двох сусідніх функціях.
- Повний Release, архітектурні й реляційні тести в CI, окремі програми міграції на чистій та попередній схемі, перевірки сумісності DTO, кешу та повторної доставки завершені. Ізольований запуск LocalDB з цього аудиту не замінює контрольні середовища CI.
- Для кожної зміни даних відомо, як знайти наявні розбіжності, що можна відновити, що має залишатися позначеним як невідоме і як відмовитися від нової реалізації без втрати підтверджених фактів.

<a id="slices"></a>
## Розбір усіх розділів Application

463 файли чотирьох Application-проєктів згруповано за першим каталогом. Разом 51 каталог та чотири групи файлів у корені проєктів. Посилання ведуть до одного або двох орієнтирів за розміром у кожній групі. Рекомендації описують контроль на межі. Прив’язка до картки пояснює, яке правило слід перевірити під час зміни. Вона не означає, що конкретний орієнтир містить відтворений дефект.

### Identity · 94

| Ділянка | Файли | Цільовий власник | Наступна перевірка або зміна | Орієнтири |
| --- | --- | --- | --- | --- |
| Abstractions | 4 | Порти ідентичності | Залишити криптографічні функції біля Identity. Угоду листування звузити до наміру й результату доставки. [OPS03](#ops03) | [TransactionalEmailMessage](../../src/backend/Modules/Identity/LangLab.Identity.Application/Abstractions/TransactionalEmailMessage.cs) · [ICryptoTokenService](../../src/backend/Modules/Identity/LangLab.Identity.Application/Abstractions/ICryptoTokenService.cs) |
| AdminUsers | 10 | Адміністрування доступу | Перевести зміну тарифу в команду ручного винятку з аудитом, строком і пріоритетом щодо угоди. [PAY03](#pay03) | [UpdateAdminUserCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/AdminUsers/UpdateAdminUserCommandHandler.cs) · [ViewAndAuditAdminUserCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/AdminUsers/ViewAndAuditAdminUserCommandHandler.cs) |
| Constants | 1 | Власники політик | Технічні ліміти зберегти локально. Для повторів листів окремо перевірити ліміт і поведінку після вичерпання. [OPS03](#ops03) | [IdentityApplicationConstants](../../src/backend/Modules/Identity/LangLab.Identity.Application/Constants/IdentityApplicationConstants.cs) |
| PasswordRecovery | 5 | Ідентичність | Зберегти видачу та перевірку маркера тут. Відокремити факт створення від статусу листа, повторно не міняти стан облікового запису. [OPS03](#ops03) | [ForgotPasswordHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/PasswordRecovery/ForgotPasswordHandler.cs) · [ResetPasswordHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/PasswordRecovery/ResetPasswordHandler.cs) |
| Privacy | 3 | Координатор даних | Версіонувати квитанції й реєстр категорій усіх учасників. Перевірити завершення після зриву одного учасника. [DEL01](#del01) [DEL02](#del02) [DEL03](#del03) | [PrivacyDataRequestService](../../src/backend/Modules/Identity/LangLab.Identity.Application/Privacy/PrivacyDataRequestService.cs) · [PrivacyDataRequestModels](../../src/backend/Modules/Identity/LangLab.Identity.Application/Privacy/PrivacyDataRequestModels.cs) |
| Profile | 7 | Профіль учня | Єдина політика навчальної мови й локалі. Вилучити запис невідомої мови з читання. [PRO01](#pro01) | [UpdateProfileCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/UpdateProfileCommandHandler.cs) · [UpdateUiLocaleCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/UpdateUiLocaleCommandHandler.cs) |
| Register | 5 | Ідентичність | Створення користувача й перевірка згоди мають один локальний результат. Перевірити збереження листа в outbox при повторі реєстрації. [OPS03](#ops03) | [RegisterUserHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Register/RegisterUserHandler.cs) · [RegisterUserRequestValidator](../../src/backend/Modules/Identity/LangLab.Identity.Application/Register/RegisterUserRequestValidator.cs) |
| Reminders | 9 | Сповіщення | Власник розкладу і дати доставки. Хост отримує готовий намір. Перевірити північ, зміну зони й локалі. [OPS04](#ops04) | [RemindersRules](../../src/backend/Modules/Identity/LangLab.Identity.Application/Reminders/RemindersRules.cs) · [SendTestReminderCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Reminders/SendTestReminderCommandHandler.cs) |
| Security | 24 | Ідентичність | Вхід, MFA й зовнішні способи автентифікації залишити тут. Звірити реальні параметри провайдера з адміністративними прапорцями. [OPS02](#ops02) | [CompleteExternalLoginCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Security/ExternalLogin/CompleteExternalLoginCommandHandler.cs) · [TotpHelper](../../src/backend/Modules/Identity/LangLab.Identity.Application/Security/TotpHelper.cs) |
| Sessions | 12 | Ідентичність | Стан сесії та версію прав змінювати незалежно. Порівняти рішення після refresh і прямого запиту. [PAY07](#pay07) | [LoginHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Sessions/LoginHandler.cs) · [RefreshSessionHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Sessions/RefreshSessionHandler.cs) |
| SystemOps | 9 | Операції платформи | Винести виконання у власників робіт. Залишити один журнал і спостережуваний фактичний стан. [OPS01](#ops01) [OPS02](#ops02) | [UpdateSettingCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/UpdateSettingCommandHandler.cs) · [SystemDefaults](../../src/backend/Modules/Identity/LangLab.Identity.Application/SystemOps/SystemDefaults.cs) |
| Verification | 4 | Ідентичність | Відокремити повторне надсилання від повторної верифікації. Перевірити вже використаний маркер і недоставлений лист. [OPS03](#ops03) | [ResendVerificationHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Verification/ResendVerificationHandler.cs) · [VerifyEmailHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Verification/VerifyEmailHandler.cs) |
| Корінь | 1 | Композиція Identity | Явно показати власника реєстру мов, проєкції прав та координатора видалення. Перевірити кількість зареєстрованих учасників. [DEL03](#del03) | [DependencyInjection](../../src/backend/Modules/Identity/LangLab.Identity.Application/DependencyInjection.cs) |

### Billing · 25

| Ділянка | Файли | Цільовий власник | Наступна перевірка або зміна | Орієнтири |
| --- | --- | --- | --- | --- |
| Checkout | 3 | Продаж | Зв’язати зовнішню сесію зі стабільним наміром. Покинута спроба не замінює чинну угоду. [PAY05](#pay05) | [CreateCheckoutSessionCommandHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Checkout/CreateCheckoutSessionCommandHandler.cs) |
| Invoices | 5 | Фінансові документи | Відокремити формування PDF від команди повернення й підтвердження коригування. [PAY01](#pay01) [PAY06](#pay06) | [AdminIssueRefundCommandHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Invoices/AdminIssueRefundCommandHandler.cs) · [DownloadInvoicePdfQueryHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Invoices/DownloadInvoicePdfQueryHandler.cs) |
| Payments | 1 | Розрахунки | Один локальний commit документів, ідентичності події й повідомлення про стан угоди. [PAY02](#pay02) | [PaymentSettlement](../../src/backend/Modules/Billing/LangLab.Billing.Application/Payments/PaymentSettlement.cs) |
| Reporting | 3 | Платіжні проєкції | Чітко визначити статуси доходу, незавершеної спроби і коригування. Звірити агрегати після часткового повернення. [PAY01](#pay01) | [GetAdminOverviewQueryHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Reporting/GetAdminOverviewQueryHandler.cs) · [ReportingModels](../../src/backend/Modules/Billing/LangLab.Billing.Application/Reporting/ReportingModels.cs) |
| Subscriptions | 5 | Угода | Перевірити поточний період, версію джерела, розклад відміни і результат порталу. [PAY03](#pay03) [PAY06](#pay06) | [CancelMySubscriptionCommandHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/CancelMySubscriptionCommandHandler.cs) · [ResumeMySubscriptionCommandHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Subscriptions/ResumeMySubscriptionCommandHandler.cs) |
| Webhooks | 2 | Приймання подій | Визначити порядок, зіставлення і відновлення для одного платежу, двох угод та невідомої події. [PAY04](#pay04) | [PaymentWebhookHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs) · [WebhooksModels](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/WebhooksModels.cs) |
| Корінь | 5 | Порти Billing | Розмежувати записи розрахунків, читання звітів і адаптер зовнішнього сервісу. Перевірити повноту операцій gateway. [PAY06](#pay06) | [IBillingRepository](../../src/backend/Modules/Billing/LangLab.Billing.Application/IBillingRepository.cs) · [BillingProjections](../../src/backend/Modules/Billing/LangLab.Billing.Application/BillingProjections.cs) |

### Content · 214

| Ділянка | Файли | Цільовий власник | Наступна перевірка або зміна | Орієнтири |
| --- | --- | --- | --- | --- |
| AdminCourses | 20 | Видання курсу | Окремі правила чернетки, релізу та видалення вже використаного уроку. [PUB04](#pub04) | [AdminCoursesModels](../../src/backend/Modules/Content/LangLab.Content.Application/AdminCourses/AdminCoursesModels.cs) · [CreateAdminCourseCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/AdminCourses/CreateAdminCourseCommandHandler.cs) |
| Catalog | 10 | Каталог і навчальна активність | Винести SaveProgress із каталогу читання до власника спроби. Залишити курс, syllabus та навігацію на проєкції релізу. [LRN03](#lrn03) [PUB01](#pub01) | [GetPublishedLessonQueryHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/GetPublishedLessonQueryHandler.cs) · [PublicCatalogModels](../../src/backend/Modules/Content/LangLab.Content.Application/Catalog/PublicCatalogModels.cs) |
| Cms | 40 | Редакційний процес | Публікація, відновлення ревізії та імпорт дають ту саму подію зміни матеріалу. Перевірити частковий пакет. [PUB03](#pub03) | [ImportCoursePackageCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Cms/ImportCoursePackageCommandHandler.cs) · [LessonBlocksAndMediaValidators](../../src/backend/Modules/Content/LangLab.Content.Application/Cms/LessonBlocksAndMediaValidators.cs) |
| Exercises | 21 | Практика | Спостережувана спроба зв’язує оцінку, команду помилки й відповідь. Окремо обробляти відмову AI. [LRN06](#lrn06) | [ExerciseGradingService](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/ExerciseGradingService.cs) · [SubmitPracticeAnswerCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/SubmitPracticeAnswerCommandHandler.cs) |
| Gamification | 7 | Нагороди | Визначити, чи перерахунок досягнень може відставати від XP. Джерелом є прийнята активність. [LRN01](#lrn01) | [RefreshAchievementsCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Gamification/RefreshAchievementsCommandHandler.cs) · [GamificationModels](../../src/backend/Modules/Content/LangLab.Content.Application/Gamification/GamificationModels.cs) |
| Grammar | 9 | Педагогічний контент | Старт практики за темою передавати через порт сесії. Перевірити зміну доступності теми до старту. [PUB01](#pub01) | [GrammarModels](../../src/backend/Modules/Content/LangLab.Content.Application/Grammar/GrammarModels.cs) · [StartTopicPracticeCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Grammar/StartTopicPracticeCommandHandler.cs) |
| Languages | 1 | Реєстр мов | Один словник активних мов і шкал. Не дублювати політику валідності у профілі та генераторі. [PRO01](#pro01) | [TargetLanguageValidator](../../src/backend/Modules/Content/LangLab.Content.Application/Languages/TargetLanguageValidator.cs) |
| Leaderboards | 8 | Спільнота | Розділити членство, публічну згоду та джерело агрегатів. Тестувати вихід, видалення й відмову від рейтингу. [DEL01](#del01) [TEAM01](#team01) | [GetLeaderboardQueryHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Leaderboards/GetLeaderboardQueryHandler.cs) · [CreateTeamChallengeCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Leaderboards/CreateTeamChallengeCommandHandler.cs) |
| Mistakes | 7 | Робота над помилками | Один ідентифікований факт помилки з кількох джерел. Повтор виправлення не породжує зайвого запису. [LRN06](#lrn06) | [StartMicroSessionCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Mistakes/StartMicroSessionCommandHandler.cs) · [RecordPracticeOutcomeCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Mistakes/RecordPracticeOutcomeCommandHandler.cs) |
| Offline | 5 | Доставка та синхронізація | Власник прийнятих ключів і відповідей. Випуск бере у видавця, мутацію надсилає в навчання. [LRN04](#lrn04) [LRN05](#lrn05) | [SyncActionsCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/SyncActionsCommandHandler.cs) · [OfflineSyncModels](../../src/backend/Modules/Content/LangLab.Content.Application/Offline/OfflineSyncModels.cs) |
| Placement | 7 | Оцінювання рівня | Зберегти унікальну спробу та остаточне рішення. Перевірити повтор після недоступності оцінювача і збереження чернетки. [AI03](#ai03) | [PlacementAssessment](../../src/backend/Modules/Content/LangLab.Content.Application/Placement/PlacementAssessment.cs) · [FinishPlacementAttemptCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Placement/FinishPlacementAttemptCommandHandler.cs) |
| Progress | 11 | Навчальна активність | Зібрати позицію, тривалість і завершення за однією політикою повтору. [LRN01](#lrn01) [LRN02](#lrn02) | [StudentRewards](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/StudentRewards.cs) · [GetProgressOverviewQueryHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Progress/GetProgressOverviewQueryHandler.cs) |
| Speech | 10 | Медіа | Кеш синтезу залежить від голосу, мови та параметрів, особистий запис вимови має інший строк. Перевірити SQL і Azurite. [DEL03](#del03) | [SpeechSynthesisService](../../src/backend/Modules/Content/LangLab.Content.Application/Speech/SpeechSynthesisService.cs) · [SpeechModels](../../src/backend/Modules/Content/LangLab.Content.Application/Speech/SpeechModels.cs) |
| Taxonomy | 14 | Каталог і локалізація видання | Стандартизувати подію зміни локалізованого поля. Перевірити всі кешовані представлення видимого тексту. [PUB05](#pub05) | [UpsertTranslationCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Taxonomy/UpsertTranslationCommandHandler.cs) · [ITaxonomyRepository](../../src/backend/Modules/Content/LangLab.Content.Application/Taxonomy/ITaxonomyRepository.cs) |
| Teams | 10 | Спільнота | Перенести до власника членства й доступу до звіту. Для місць та періоду призначення потрібна явна політика. [TEAM01](#team01) [TEAM02](#team02) | [GetTeamProgressQueryHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Teams/GetTeamProgressQueryHandler.cs) · [AcceptInviteCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Teams/AcceptInviteCommandHandler.cs) |
| Vocabulary | 33 | Словник та навчальний шлях | Розвести запис слова, повторення і вступ до курсу. Зміна інтервалу та факт помилки мають спільний ключ. [LRN06](#lrn06) | [LexemeLookupHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Lookup/LexemeLookupHandler.cs) · [GetLearningPathQueryHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/LearningPath/GetLearningPathQueryHandler.cs) |
| Корінь | 1 | Композиція Content | Перевірити напрям портів до профілю й AI. Виділити окремі інтерфейси видання, навчання й команд. [PUB01](#pub01) | [DependencyInjection](../../src/backend/Modules/Content/LangLab.Content.Application/DependencyInjection.cs) |

### Ai · 130

| Ділянка | Файли | Цільовий власник | Наступна перевірка або зміна | Орієнтири |
| --- | --- | --- | --- | --- |
| Abstractions | 7 | Технічна платформа AI | Контракти провайдера відділити від одиниці обліку бюджету та продуктового результату. [AI01](#ai01) | [AiProviderModels](../../src/backend/Modules/Ai/LangLab.Ai.Application/Abstractions/AiProviderModels.cs) · [IAiRepository](../../src/backend/Modules/Ai/LangLab.Ai.Application/Abstractions/IAiRepository.cs) |
| Admin | 18 | Експлуатація моделей | Версії агента й оцінки належать платформі. Зміна версії визначає форму кешованого результату. [AI04](#ai04) | [EvaluateVersionCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Admin/EvaluateVersionCommandHandler.cs) · [AdminAiDtos](../../src/backend/Modules/Ai/LangLab.Ai.Application/Admin/AdminAiDtos.cs) |
| CourseArchitect | 5 | Авторська студія та адаптер генерації | Студія приймає план і дозволяє публікацію. Генератор повертає перевірену структуру без запису статусу курсу. [PUB01](#pub01) | [AiCourseArchitectService](../../src/backend/Modules/Ai/LangLab.Ai.Application/CourseArchitect/AiCourseArchitectService.cs) · [SyllabusOutline](../../src/backend/Modules/Ai/LangLab.Ai.Application/CourseArchitect/SyllabusOutline.cs) |
| ExerciseGenerator | 8 | Генерація навчальних завдань | Розділити версію створеного набору і старт однієї чи кількох практик. [AI05](#ai05) [AI06](#ai06) | [ExerciseGeneratorRules](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/ExerciseGeneratorRules.cs) · [GenerateExerciseSetCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/GenerateExerciseSetCommandHandler.cs) |
| Exercises | 1 | Адаптер оцінки | Повертати структурований результат або недоступність. Ключ оцінки походить від спроби практики. [LRN06](#lrn06) | [AiExerciseGrader](../../src/backend/Modules/Ai/LangLab.Ai.Application/Exercises/AiExerciseGrader.cs) |
| Gateway | 3 | Платформне виконання | Виділити власника бюджету, стан фізичної спроби, нормалізацію повтору та журнал. [AI01](#ai01) [AI03](#ai03) | [AgentRunner](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs) · [AgentRunModels](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunModels.cs) |
| Placement | 5 | Адаптер оцінювання | Порівняти прямі AI-тести рівня з контрактом IPlacementAssessor. Єдиний власник збереженого академічного рішення. [AI04](#ai04) | [EvaluatePlacementTestCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Placement/EvaluatePlacementTestCommandHandler.cs) · [PlacementQuestionBank](../../src/backend/Modules/Ai/LangLab.Ai.Application/Placement/PlacementQuestionBank.cs) |
| Prompts | 1 | Конфігурація AI | Версіонувати шаблон та схему як частини результату. Перевірити повтор після зміни версії. [AI04](#ai04) | [PromptTemplateRenderer](../../src/backend/Modules/Ai/LangLab.Ai.Application/Prompts/PromptTemplateRenderer.cs) |
| Retrieval | 6 | Пошукова проєкція | Зберігати джерело, release та маркер вилучення. Звіряти активні записи між SQL і векторним індексом. [PUB03](#pub03) | [KnowledgeRetrievalService](../../src/backend/Modules/Ai/LangLab.Ai.Application/Retrieval/KnowledgeRetrievalService.cs) · [KnowledgeReindexHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Retrieval/KnowledgeReindexHandler.cs) |
| Roleplay | 13 | Діалог | Перевірити повтор репліки при зміні стану сесії. Спільна політика витрат із тьютором. [AI03](#ai03) | [RoleplayTurnHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Roleplay/Turns/RoleplayTurnHandler.cs) · [RoleplayScenarioCatalog](../../src/backend/Modules/Ai/LangLab.Ai.Application/Roleplay/RoleplayScenarioCatalog.cs) |
| Safety | 2 | Перевірка контенту й звернення | Розмежувати результат модерації та життєвий цикл скарги. Перевірити правила фактичного зберігання. [DEL03](#del03) | [AiSafetyServices](../../src/backend/Modules/Ai/LangLab.Ai.Application/Safety/AiSafetyServices.cs) · [AiSafetyReportHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Safety/AiSafetyReportHandler.cs) |
| Speaking | 10 | Практика вимови | Строк життя запису голосу належить спробі. Для технічного журналу обмежити залежність від особистих даних. [DEL02](#del02) | [CreateSpeakingAttemptCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Speaking/CreateSpeakingAttemptCommandHandler.cs) · [SpeakingPromptCatalog](../../src/backend/Modules/Ai/LangLab.Ai.Application/Speaking/SpeakingPromptCatalog.cs) |
| StudyPlanner | 7 | План навчання | Відділити прийнятий план і виконання кроків від разової генерації рекомендації. Підтверджений план зберігається при повторі AI. [AI04](#ai04) | [GenerateStudyPlanCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/StudyPlanner/GenerateStudyPlanCommandHandler.cs) · [AiStudyPlanRules](../../src/backend/Modules/Ai/LangLab.Ai.Application/StudyPlanner/AiStudyPlanRules.cs) |
| Translation | 26 | Знання та переклади | Розвести спільний переклад і персональну історію. Зберегти підтверджену доставку аудиту і перевірку свіжості між хостами. [DEL03](#del03) | [TranslationGeneration](../../src/backend/Modules/Ai/LangLab.Ai.Application/Translation/TranslationGeneration.cs) · [ResolveTranslationBatchCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Translation/ResolveTranslationBatchCommandHandler.cs) |
| Tutor | 8 | Діалог | Тотожність повідомлення відокремити від фізичної спроби провайдера. Перевірити повтор різними транспортами. [AI03](#ai03) | [SendMessageCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Tutor/SendMessageCommandHandler.cs) · [CreateConversationCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Tutor/CreateConversationCommandHandler.cs) |
| Workflows | 2 | Оркестрація AI | Кожен крок має результат і бюджет, весь workflow має політику зберігання та відновлення. [DEL02](#del02) [AI07](#ai07) | [AgentWorkflowCoordinator](../../src/backend/Modules/Ai/LangLab.Ai.Application/Workflows/AgentWorkflowCoordinator.cs) · [AgentWorkflowModels](../../src/backend/Modules/Ai/LangLab.Ai.Application/Workflows/AgentWorkflowModels.cs) |
| Writing | 7 | Оцінка письма | Відбиток результату включає версію фактичної відповіді учня та критерії. Перевірити повтор після редагування. [AI04](#ai04) | [AiWritingReviewRules](../../src/backend/Modules/Ai/LangLab.Ai.Application/Writing/AiWritingReviewRules.cs) · [CreateWritingReviewCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Writing/CreateWritingReviewCommandHandler.cs) |
| Корінь | 1 | Композиція Ai | Перевірити обов’язкові залежності платформи й адаптери для оцінювання та перекладу. Виняток при відсутньому провайдері має бути визначеним. [AI07](#ai07) | [DependencyInjection](../../src/backend/Modules/Ai/LangLab.Ai.Application/DependencyInjection.cs) |

### API, спільні компоненти й інструменти

| Ділянка | Що залишити | Межа і тест |
|---|---|---|
| API, 57 файлів | Маршрути, валідацію HTTP-запитів, контекст, складання проєкцій читання. | Винести оркестрацію двох записів з [CatalogEndpoints.cs L132](../../src/backend/LangLab.Api/Endpoints/CatalogEndpoints.cs#L132), правило розкладу з [ReminderDispatchHostedService.cs L43](../../src/backend/LangLab.Api/Notifications/ReminderDispatchHostedService.cs#L43). Перевірити, що маршрути UI й фонового виклику дають той самий результат. |
| BuildingBlocks, 33 файли | Час, базові результати та технічні примітиви. | Визначення тарифу [PlanEntitlements.cs L69](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Domain/Constants/PlanEntitlements.cs#L69) має продуктового власника. Навчальні цілі [LearningGoalCatalog.cs L1](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Domain/Learning/LearningGoalCatalog.cs#L1) потребують одного редактора правил. Зміна тарифу не повинна змінювати домен уроку. |
| Імпортер та Migrator, 14 файлів | Окремі адаптери імпорту і розгортання схеми. | Зіставити [ContentImportEngine.cs L1](../../src/backend/tools/ContentImporter/ContentImportEngine.cs#L1) та [EfContentImportRepository.cs L1](../../src/backend/tools/ContentImporter/EfContentImportRepository.cs#L1) з випуском через CMS. Після імпорту перевірити видимість, ключі джерела, інвалідацію та зняття старого випуску. Окремо мігрувати всі чотири модулі на порожній і попередній схемі та повторити запуск. |

<a id="refs"></a>
## Залежності, яких не видно з назви модуля

### Масштаб і напрям посилань

Основний C# виключає тести й міграції. DbSet — кількість явно оголошених наборів у файлі контексту. Це індикатор площі моделі, без підрахунку таблиць, які налаштовані інакше. Міжмодульні зв’язки взято з XML ProjectReference. Рядок показує об’єднання Application та Infrastructure. Внутрішні посилання на власні шари й BuildingBlocks пропущено.

| Модуль | Основні C# | Рядки | Файли Contracts | DbSet | Зовнішні модулі |
| --- | --- | --- | --- | --- | --- |
| Identity | 169 | 8465 | 12 | [23](../../src/backend/Modules/Identity/LangLab.Identity.Infrastructure/Persistence/IdentityDbContext.cs) | [Content.Contracts](../../src/backend/Modules/Content/LangLab.Content.Contracts/LangLab.Content.Contracts.csproj) |
| Billing | 48 | 2514 | 1 | [8](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Persistence/BillingDbContext.cs) | [Identity.Contracts](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/LangLab.Identity.Contracts.csproj) |
| Content | 312 | 24473 | 7 | [53](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Persistence/ContentDbContext.cs) | [Ai.Contracts](../../src/backend/Modules/Ai/LangLab.Ai.Contracts/LangLab.Ai.Contracts.csproj) · [Identity.Contracts](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/LangLab.Identity.Contracts.csproj) |
| Ai | 214 | 17464 | 15 | [20](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/AiDbContext.cs) | [Content.Contracts](../../src/backend/Modules/Content/LangLab.Content.Contracts/LangLab.Content.Contracts.csproj) · [Identity.Contracts](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/LangLab.Identity.Contracts.csproj) |

Логічний граф має двосторонні зв’язки **Content ↔ Ai** та **Content ↔ Identity**. Через ці зв’язки Identity, Ai та Content взаємно досяжні. Окремі Contracts дозволяють скласти проєкти без циклу посилань на реалізації. Для бізнес-рішень варто розірвати лише залежності, які примушують узгоджувати чужі зміни або завершувати дві транзакції одночасно.

- **Content ↔ Ai.** Практика замовляє оцінювання, а генератор стартує практику. Оцінка повертає дані без команди на запис у Content. Запуск сесії потребує стійкого ключа. Злиття обох модулів не усуне різницю між оплатою виклику провайдера й зарахуванням відповіді учня.
- **Identity ↔ Content.** Реєстр мов використовується в профілі, навчальний контекст запитується у зворотному напрямку. Найменша зміна — адаптер реєстру та єдиний власник вибору мови. Виділення окремого сервісу виправдане тільки за незалежного життєвого циклу довідника.
- **Billing → Identity.** Синхронний запис тарифу односторонній на рівні посилань, але потребує надійної доставки й відновлення. Впровадити один наскрізний сценарій із PAY02 раніше за загальний транспорт повідомлень.
- **Учасники видалення → Identity.Contracts.** Реєстрація реалізацій обертає напрям виконання. Координатор викликає модулі, хоча посилання під час компіляції веде до контракту Identity. Винесення інтерфейсу в спільну збірку саме по собі не знайде пропущені категорії DEL01 і DEL02.

### Конкретні місця стику

Нижче показано згадки типів у вихідних файлах іншого модуля. Вибірка за іменем публічного типу й наявністю простору імен Contracts. Вона допомагає знайти споживачів, включає DI і може враховувати коментарі. Виклики через хост розглядаються окремо. Назва типу чи реєстрація сама по собі не доводить виклику при виконанні.

| Посилання | Контракт | Файлів | Де перевірити |
| --- | --- | --- | --- |
| Content → Ai | [IAiCourseArchitect.cs](../../src/backend/Modules/Ai/LangLab.Ai.Contracts/IAiCourseArchitect.cs) | 2 | [GenerateCourseBlueprintCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Cms/GenerateCourseBlueprintCommandHandler.cs#L9), [GenerateLessonBlocksCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Cms/GenerateLessonBlocksCommandHandler.cs#L9) |
| Content → Ai | [IAiExerciseGrader.cs](../../src/backend/Modules/Ai/LangLab.Ai.Contracts/IAiExerciseGrader.cs) | 1 | [SubmitPracticeAnswerCommandHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Exercises/SubmitPracticeAnswerCommandHandler.cs#L18) |
| Content → Ai | [IContextualTranslator.cs](../../src/backend/Modules/Ai/LangLab.Ai.Contracts/Translation/IContextualTranslator.cs) | 1 | [LexemeLookupHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Lookup/LexemeLookupHandler.cs#L18) |
| Content → Ai | [TranslationModels.cs](../../src/backend/Modules/Ai/LangLab.Ai.Contracts/Translation/TranslationModels.cs) | 1 | [LexemeLookupHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Lookup/LexemeLookupHandler.cs#L60) |
| Ai → Content | [CatalogReadContracts.cs](../../src/backend/Modules/Content/LangLab.Content.Contracts/CatalogReadContracts.cs) | 1 | [KnowledgeReindexHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Retrieval/KnowledgeReindexHandler.cs#L6) |
| Ai → Content | [IPlacementAssessor.cs](../../src/backend/Modules/Content/LangLab.Content.Contracts/IPlacementAssessor.cs) | 3 | [DependencyInjection](../../src/backend/Modules/Ai/LangLab.Ai.Application/DependencyInjection.cs#L30), [OnboardingPlacementAssessor](../../src/backend/Modules/Ai/LangLab.Ai.Application/Placement/OnboardingPlacementAssessor.cs#L13), [AiStructuredOutputJsonContext](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/AgentFramework/AiStructuredOutputJsonContext.cs#L28) |
| Ai → Content | [IPublishedLessonCatalogReader.cs](../../src/backend/Modules/Content/LangLab.Content.Contracts/Catalog/IPublishedLessonCatalogReader.cs) | 2 | [AiStudyPlanRules](../../src/backend/Modules/Ai/LangLab.Ai.Application/StudyPlanner/AiStudyPlanRules.cs#L23), [GenerateStudyPlanCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/StudyPlanner/GenerateStudyPlanCommandHandler.cs#L19) |
| Identity → Content | [LanguageContracts.cs](../../src/backend/Modules/Content/LangLab.Content.Contracts/LanguageContracts.cs) | 1 | [UpdateProfileCommandHandler](../../src/backend/Modules/Identity/LangLab.Identity.Application/Profile/UpdateProfileCommandHandler.cs#L15) |
| Ai → Content | [LanguageContracts.cs](../../src/backend/Modules/Content/LangLab.Content.Contracts/LanguageContracts.cs) | 1 | [CreateSpeakingAttemptCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/Speaking/CreateSpeakingAttemptCommandHandler.cs#L18) |
| Ai → Content | [PrivatePracticeContracts.cs](../../src/backend/Modules/Content/LangLab.Content.Contracts/PrivatePracticeContracts.cs) | 1 | [StartPrivateSessionCommandHandler](../../src/backend/Modules/Ai/LangLab.Ai.Application/ExerciseGenerator/StartPrivateSessionCommandHandler.cs#L11) |
| Billing → Identity | [IDataRetentionHandler.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/Privacy/IDataRetentionHandler.cs) | 2 | [DependencyInjection](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/DependencyInjection.cs#L34), [BillingDataRetentionHandler](../../src/backend/Modules/Billing/LangLab.Billing.Infrastructure/Retention/BillingDataRetentionHandler.cs#L8) |
| Content → Identity | [IDataRetentionHandler.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/Privacy/IDataRetentionHandler.cs) | 2 | [DependencyInjection](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/DependencyInjection.cs#L89), [ContentDataRetentionHandler](../../src/backend/Modules/Content/LangLab.Content.Infrastructure/Retention/ContentDataRetentionHandler.cs#L8) |
| Ai → Identity | [IDataRetentionHandler.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/Privacy/IDataRetentionHandler.cs) | 2 | [DependencyInjection](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/DependencyInjection.cs#L72), [AiDataRetentionHandler](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Retention/AiDataRetentionHandler.cs#L8) |
| Ai → Identity | [IEntitlementChecker.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/Authorization/IEntitlementChecker.cs) | 1 | [AiTranslationProvider](../../src/backend/Modules/Ai/LangLab.Ai.Application/Translation/AiTranslationProvider.cs#L12) |
| Ai → Identity | [IIdentityOperations.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/SystemOperations/IIdentityOperations.cs) | 4 | [ITranslationAdministrationStore](../../src/backend/Modules/Ai/LangLab.Ai.Application/Translation/ITranslationAdministrationStore.cs#L25), [TranslationRevisionEditor](../../src/backend/Modules/Ai/LangLab.Ai.Application/Translation/TranslationRevisionEditor.cs#L13), [TranslationAdministrationStore](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Persistence/TranslationAdministrationStore.cs#L57), [TranslationAuditDispatcher](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Translation/TranslationAuditDispatcher.cs#L11) |
| Billing → Identity | [IUserBillingPlanSync.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/IUserBillingPlanSync.cs) | 2 | [PaymentSettlement](../../src/backend/Modules/Billing/LangLab.Billing.Application/Payments/PaymentSettlement.cs#L10), [PaymentWebhookHandler](../../src/backend/Modules/Billing/LangLab.Billing.Application/Webhooks/PaymentWebhookHandler.cs#L19) |
| Content → Identity | [IUserLearningContextReader.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/IUserLearningContextReader.cs) | 1 | [LexemeLookupHandler](../../src/backend/Modules/Content/LangLab.Content.Application/Vocabulary/Lookup/LexemeLookupHandler.cs#L16) |
| Ai → Identity | [IUserLearningContextReader.cs](../../src/backend/Modules/Identity/LangLab.Identity.Contracts/IUserLearningContextReader.cs) | 1 | [AgentRunner](../../src/backend/Modules/Ai/LangLab.Ai.Application/Gateway/AgentRunner.cs#L26) |

### Що показує історія

У вибірці `git log --no-merges --name-only -n 80 -- src/backend` доступні 77 комітів. 73 торкалися робочого C# за тим самим відбором без міграцій і тестів. Великі коміти змішують функції, тому додатково розглянуто 63 з максимум 30 зміненими файлами основного C#. Попарний підрахунок включає коміти з трьома або чотирма модулями. Дані описують спільні зміни шляхів і не встановлюють причинності.

| Пара | Спільні з 73 | Спільні з 63 | Приклади з меншої вибірки |
| --- | --- | --- | --- |
| Identity + Billing | 9 | 2 | `5b571bb`, `f2cf368` |
| Identity + Content | 13 | 5 | `5b571bb`, `03c8c7e`, `ecc21ea`, `b9c299a` |
| Identity + Ai | 11 | 3 | `5b571bb`, `b1c4da8`, `03c8c7e` |
| Billing + Content | 7 | 1 | `5b571bb` |
| Billing + Ai | 7 | 1 | `5b571bb` |
| Content + Ai | 16 | 7 | `69456d1`, `5b571bb`, `16fa76a`, `1803cb2` |

Розмір Content та кількість суміжних сценаріїв роблять цей модуль першим кандидатом на **внутрішнє** розділення за власниками правил. Те, що зміни у трьох модулях часто потрапляли в один коміт, також узгоджується з великими функціональними поставками. Перевіряти рішення після перенесення одного сценарію за кількістю місць зміни, узгодженістю commit і можливістю незалежно перевірити його через порт.

### Контроль архітектурних меж і подальші перевірки

| Чинне правило | Сліпа зона | Додаткова перевірка |
|---|---|---|
| [ModularMonolithArchitectureTests.cs L55](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs#L55) організує обробники навколо одного use case. | Два виклики в одному endpoint можуть рознести один інваріант між транзакціями. | Зафіксувати карту запису. Тест через HTTP симулює відмову другої частини LRN03. |
| [ModularMonolithArchitectureTests.cs L74](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs#L74) та [ModularMonolithArchitectureTests.cs L98](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs#L98) контролюють шари й ProjectReference. | Контракт може передавати команду без ключа, причинності й версії. | Спільні тести виробника та споживача для PAY02 і AI05. У CI перевіряти приклад повтору і старої версії. |
| [Перевірки залежностей](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.Boundaries.cs) контролюють посилання проєктів і збірок, пакети адаптерів та дозволені зв’язки через Contracts. [Перевірка схем](../../tests/architecture/LangLab.ArchitectureTests/SchemaOwnership.cs) охоплює операції міграцій в обох напрямках, зовнішні ключі й SQL у літералах модулів. | Складений під час виконання SQL може залишитися поза статичним аналізом. Інструмент звірки навмисно читає кілька схем поза модулями. | Перевіряти права облікових записів SQL у середовищі розгортання і проходження негативних тестів у CI. |
| [ModularMonolithArchitectureTests.cs L140](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs#L140) обмежує інфраструктурні залежності HTTP. | Правило не доводить відсутність прикладної логіки у фоновому процесі чи сервіс-локаторі. | Інтеграційна перевірка реєстрацій DI, життєвого циклу та запуску однакової політики з HTTP й background. |
| [ModularMonolithArchitectureTests.cs L318](../../tests/architecture/LangLab.ArchitectureTests/ModularMonolithArchitectureTests.cs#L318) регулює файли сутностей. | Розмір файла не визначає, хто має право змінювати таблицю та чи достатній ключ повтору. | Для LessonProgress, UserLanguageStats, UsageReservation і User.PlanCode задати перелік дозволених місць запису. Додати тести атомарності й захисту від подвійного ефекту. |
| [DeletionRecoveryTests.cs L43](../../src/backend/LangLab.Api.Tests/DeletionRecoveryTests.cs#L43) відновлює виконання запиту після збою. | Зелений тест підрахунку не доводить охоплення всіх копій даних. | Перевірити заповнений набір усіх категорій, запити після завершення й повтор зі старою версією квитанції. |
| [OfflineProgressSyncTests.cs L46](../../src/backend/Modules/Content/LangLab.Content.Tests/OfflineProgressSyncTests.cs#L46) перевіряє повтор і конфлікт редакції. | Підміна репозиторію не тестує фактичні SQL-предикати, проєкції й каскади. | Порівняти той самий seed між online, offline та джерелом індексу через мігровані контексти. |

### Обережне спрощення

У перевірених робочих C# файлах не знайдено іменних згадок [IOutboxWriter.cs L1](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Application/Abstractions/IOutboxWriter.cs#L1), [IUnitOfWork.cs L1](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Application/Abstractions/IUnitOfWork.cs#L1), [IIntegrationEventHandler.cs L1](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Application/Abstractions/IIntegrationEventHandler.cs#L1), [IDomainEventHandler.cs L1](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Application/Abstractions/IDomainEventHandler.cs#L1) та [ICacheableQuery.cs L1](../../src/backend/BuildingBlocks/LangLab.BuildingBlocks.Application/Abstractions/ICacheableQuery.cs#L1) поза їхніми файлами оголошень. Перед вилученням перевірити використання збірок зовнішніми споживачами, генерацію, DI й відображення типів. Для доставки тарифу порівняти фактичний механізм [TranslationAuditDispatcher.cs L17](../../src/backend/Modules/Ai/LangLab.Ai.Infrastructure/Translation/TranslationAuditDispatcher.cs#L17) із мінімальною потребою цього сценарію. Не вводити ще один загальний посередник без перевіреного споживача.

[До пріоритетів](#issues) · [До черги змін](#rollout) · [До початку](#summary)
