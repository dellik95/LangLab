# LangLab Web

Angular-застосунок використовує npm і спільну API-проксі для локального запуску. Виконуйте команди з каталогу `src/frontend/langlab-web`.

```powershell
npm ci
npm start
```

Відкрийте [локальний застосунок](http://localhost:4200). Правила у [proxy.conf.json](proxy.conf.json) пересилають запити API, перевірки стану та SignalR на `http://localhost:5080`. Підготовку бекенду й пошти описано в [інструкції локального запуску](../../../docs/integrations-and-local-stack.md).

Функціональні сторінки містяться в `src/app/features`, загальні компоненти в `src/app/shared`, а служби застосунку в `src/app/core`. Див. [довідник фронтенду](../../../docs/frontend.md).

## Перевірки

CI використовує Node.js 24. Локально перевірено з Node.js 26.10.0, npm 11.19.1, Angular 22.3.0, Vitest 5.1.2 і Playwright 1.65.1. Встановлюйте залежності через `npm ci` в обох каталогах.

```powershell
npm run i18n:check
npm run check:boundaries
npx tsc --noEmit -p tsconfig.app.json
npx tsc --noEmit -p tsconfig.spec.json
npm test -- --watch=false
npm run build
```

Перевірка меж використовує production-конфігурацію TypeScript. Два наявні винятки для офлайн-сховища і плеєра перелічені в [тесті](scripts/boundaries.test.mjs). Після виділення спільних контрактів у межах API1 видаліть відповідні винятки.

### Ізольований Chromium

З каталогу фронтенду перейдіть до [тестів Playwright](../../../tests/e2e). Команда `test:mocked` запускає локальний перегляд останньої production-збірки на `127.0.0.1:4173` і зупиняє його після тестів. Порт має бути вільним. Після змін у застосунку повторіть `npm run build` перед перевіркою. Тести використовують контрольовані HTTP-відповіді, окремі браузерні контексти та IndexedDB без service worker.

```powershell
Set-Location ../../../tests/e2e
npm ci
npx playwright install chromium
npm run test:mocked
```

### Повний стек

Для `npm run test:stack` у каталозі `tests/e2e` потрібні запущені застосунок, API і Mailpit з окремою тестовою базою. Сценарії створюють облікові записи й курси. Набір включає перевірку доступності сторінок після входу.

Для інших локальних портів задайте `E2E_BASE_URL`, `E2E_API_URL` та `MAILPIT_URL`. Перевірки доступності окремо запускаються командою `npm run test:a11y`.
