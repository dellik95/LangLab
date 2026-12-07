# ADR-004: Мультимовні конвенції LangLab (R1–R8)

**Статус:** Прийнято  
**Пов’язані задачі:** `#103` (`ML01`), `#104` (`ML02`), `#105` (`ML04`), `#106` (`I18N`), `#112` (`ML03`), `#114` (`ML05`)

## Контекст

LangLab запускається з однією цільовою мовою — **іспанською (`es`)**, наступною запланованою цільовою мовою є **англійська (`en`)** (наприклад, вивчення `en` українською: `instructionLocale=uk`, `targetLanguage=en`). Мови інтерфейсу у MVP — **українська (`uk`)** та **англійська (`en`)**. Додавання нових цільових мов не вимагає зміни базової схеми БД, контрактів API або переписування UI.

У системі чітко розрізняються три різні мовні осі:
1. **`targetLanguage`** — мова, яку студент вивчає (`es` на старті, далі `en` та інші).
2. **`uiLocale`** — мова інтерфейсу платформи (`uk`, `en`).
3. **`instructionLocale`** — мова пояснень, перекладів і формулювань у навчальному контенті (`uk`, `en`; для курсів із перекладом відрізняється від `targetLanguage`).

## Правила (R1–R8)

- **R1 · Цільова мова на кожній сутності.** Кожна контентна й навчальна сутність містить `targetLanguage` (BCP-47, наприклад `es`, опційний варіант `es-ES` / `es-419`), а пояснення й переклади — `instructionLocale`.
- **R2 · Жодних назв конкретної мови у схемах.** Колонки на кшталт `spanish` заборонені; використовується `text` + `targetLanguage`. Іспанські приклади (`Verbos reflexivos`, `Yo ___ a las siete`, сценарій ресторану) позначаються як контрольний фікстур для `es`.
- **R3 · Реєстр мов `Language`.** Таблиця зберігає конфігурацію кожної мови (див. контракт нижче). На старті `isEnabled=true` лише для `es`. Поки активна одна мова, перемикач цільової мови в UI приховано, але API завжди приймає або підставляє `targetLanguage`.
- **R4 · Стан навчання, XP і серії окремо для кожної мови.** Рівень, цілі, запис на курс, словник, черга SRS, помилки, AI-історія, **XP та серії занять** зберігаються окремо за парою `(userId, targetLanguage)`.
- **R5 · Нормалізація відповідей за профілем мови.** Реєстр `ITextNormalizer` застосовує Unicode NFC, локале-залежний case folding, політику наголосів (`strict` або `lenient` із підказкою, де `ñ` ніколи не прирівнюється до `n`) та опційність `¿¡`.
- **R6 · Доступність мовних фрагментів (WCAG 3.1.2).** Усі тексти цільовою мовою рендеряться з атрибутом `lang` і `dir` (`ltr`/`rtl`). Поля введення відповіді мають `lang`, `spellcheck="false"` та панель спецсимволів із реєстру `Language`.
- **R7 · Параметризовані AI-промпти.** Шаблони агентів приймають `{targetLanguage}`, `{targetVariant}`, `{instructionLocale}`, `{levelScale}`, `{levelCode}` і підтримують опційні мовні оверрайди та окремі еталонні набори оцінювання (`#116`).
- **R8 · Шкала рівнів як пара `(levelScale, levelCode)`.** Рівні не зашиваються як enum лише для CEFR — це дозволяє додати JLPT/HSK у майбутньому.

## Технічні контракти (.NET 11 & Angular 22.3)

### 1. Value Objects та реєстр мов (C# / .NET 11)

```csharp
public readonly record struct LanguageCode(string Value); // BCP-47: "es", "en", "uk"
public readonly record struct Level(string Scale, string Code); // ("CEFR", "A2")

public sealed record LanguageProfileDto(
    string Code,                 // "es"
    string DefaultVariant,       // "es-ES"
    bool IsEnabled,
    string LevelScale,           // "CEFR"
    string WritingDirection,     // "ltr"
    string AccentColor,          // "#F5A623"
    IReadOnlyList<string> SpecialChars, // ["ñ","á","é","í","ó","ú","ü","¿","¡"]
    string TtsVoice,             // "es-ES-ElviraNeural"
    string SttLocale,            // "es-ES"
    string NormalizationProfile  // "es-default"
);

public interface ITextNormalizer
{
    string LanguageCode { get; }
    NormalizationResult Normalize(string input, AccentPolicy policy);
}
```

### 2. Як додається друга цільова мова (`en`) без змін коду
1. У таблицю `content.Languages` додається запис `en` (`DefaultVariant="en-GB"`, `SpecialChars=[]`, `TtsVoice="en-GB-SoniaNeural"`, `NormalizationProfile="en-default"`, `IsEnabled=true`).
2. Реєструється `EnglishNormalizer` у `LanguageNormalizerRegistry` (NFC, апострофи `’`/`'`, скорочення `don't`).
3. Щойно `GET /api/languages` повертає > 1 активної мови, Angular-оболонка автоматично показує перемикач цільової мови, а `UserLanguageProfile` та `UserLanguageXp` створюють ізольований прогрес для `(userId, "en")`.
