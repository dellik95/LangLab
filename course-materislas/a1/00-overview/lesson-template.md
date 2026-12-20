# Канонічний шаблон уроку / Canonical Lesson Specification (LangLab Spanish A1)

Усі 40 уроків курсу (`lesson-01.md` – `lesson-40.md`) **зобов'язані** дотримуватися єдиної структури, щоб забезпечити однорідність навчання та зручне перенесення у формат `UnitDetailDocument` / `langlab.handbook.v1` системи LangLab.

Every one of the 40 lessons MUST follow this exact bilingual (UK + EN) structure.

---

## Обов'язкові секції кожного уроку / Mandatory Sections

```markdown
# Урок XX / Lesson XX: <Назва іспанською>

## 1. Основна інформація / Basic Information
- **Назва іспанською (ES):** ...
- **Назва українською (UK):** ...
- **Title in English (EN):** ...
- **Модуль / Module:** Module XX — ...
- **Номер уроку / Lesson Number:** XX / 40
- **Рівень / Level:** CEFR A1 (Easy / Foundation / Core / Consolidation)
- **Орієнтовна тривалість / Estimated Duration:** 45–60 хв / 45–60 min
- **Місце дії / Setting in Spain:** <Місто, Іспанія>
- **Передумови / Prerequisites:** Уроки ... (конкретні правила)
- **Короткий опис (UK):** ...
- **Short Description (EN):** ...
- **Навчальні цілі (UK):** (3–5 конкретних вимірюваних цілей)
- **Learning Objectives (EN):** (exact parallel 3–5 objectives)

## 2. Теоретичний матеріал / Theoretical Material
*(Повні рівноцінні блоки УКРАЇНСЬКОЮ та АНГЛІЙСЬКОЮ — жодних скорочень в EN!)*
Для кожної граматичної теми уроку:
1. Що це за правило / What the rule is
2. Для чого використовується / Why it is used
3. Коли використовується / When to use it
4. Як утворюється / How it is formed
5. Таблиці відмінювання / граматичні схеми (за потреби)
6. Приклади правильного використання (ES / UK / EN)
7. Винятки / Exceptions
8. Типові помилки (із поясненням причини та виправленням — окремо для носіїв UK та EN, де доречно)
9. Порівняння зі схожими конструкціями / Comparisons with similar structures & UK/EN contrasts
10. Короткий підсумок правила / Brief rule summary

## 3. Приклади вживання / Usage Examples
Таблиця `| Español | Українська | English | Коментар / Note |` (мінімум 6–8 речень із використанням ЛИШЕ вивченої граматики й лексики).

## 4. Словниковий запас / Vocabulary
Таблиця `| Español (з артиклем) | Українська | English | Частина мови / POS | Вимова / IPA | Приклад / Example |` (12–25 цільових слів/фраз уроку).

## 5. Діалоги та контекст / Dialogues & Context
1–2 реалістичні діалоги або автентичні міні-тексти в Іспанії (для L01–L02 — аудіо-фонетичні мікросцени/диктування):
- Текст іспанською (ES)
- Переклад українською (UK)
- English Translation (EN)
- Розбір нової лексики та граматичних конструкцій (UK + EN)

## 6. Практичні завдання / Practical Exercises
Мінімум 5–6 різнотипних завдань, розподілених за складністю:
- **Рівень Easy (1–2 вправи):** Multiple Choice / Matching / Recognition
- **Рівень Medium (2 вправи):** Fill in the Blanks / Word Ordering / Error Correction / Translation
- **Рівень Hard (1–2 вправи):** Reading or Listening Comprehension / Sentence Building / Writing / Speaking / Real-life Scenario (з чіткими критеріями самоперевірки)
Усі інструкції подаються **українською та англійською**!

## 7. Ключі та пояснення відповідей / Answer Key & Explanations
Для кожного пункту вправ 6.x:
- Правильна відповідь (+ допустимі альтернативи, де доречно)
- Підказка (UK / EN)
- Пояснення правильної відповіді та розбір типових помилкових варіантів (UK / EN)
- Для відкритих завдань (Writing / Speaking) — модельна відповідь (ES) та чекліст самоперевірки (UK / EN)

## 8. Підсумок уроку та експрес-перевірка / Lesson Summary & Quick Check
- Основні правила (UK / EN)
- Ключові слова та конструкції
- Найпоширеніші помилки, яких слід уникати (UK / EN)
- Чекліст «Після цього уроку я вмію… / After this lesson, I can…» (UK / EN)
- **Експрес-перевірка (5 запитань) + ключі** (UK / EN)
```

---

## Суворі правила якості для авторів уроків / Non-Negotiable Authoring Rules
1. **ZERO UNTAUGHT GRAMMAR:** перевіряй кожне іспанське речення у прикладах, діалогах і вправах за `curriculum-map.md`.
2. **TRUE BILINGUAL PARITY:** англійська версія повинна мати ту саму повноту, глибину, кількість прикладів і розборів помилок, що й українська.
3. **EUROPEAN SPANISH (`es-ES`):** завжди включай форму `vosotros/vosotras` у таблицях, використовуй норми Іспанії (`coger el metro`, `piso`, `zumo`, `patatas`, `ordenador`, `móvil`, `vale`), дотримуйся бездоганних `¿ ?`, `¡ !` і тильд.
4. **NO PLACEHOLDERS:** ніколи не пиши «і т. д.», «додайте схожі речення» або скорочені ключі. Кожна вправа повинна бути повністю готова до проходження студентом самостійно.
