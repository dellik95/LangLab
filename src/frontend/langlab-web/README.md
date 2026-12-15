# LangLab Web

Angular-застосунок використовує npm і спільну API-проксі для локального запуску. Виконуйте команди з каталогу `src/frontend/langlab-web`.

```powershell
npm ci
npm start
```

Відкрийте [локальний застосунок](http://localhost:4200). Правила у [proxy.conf.json](proxy.conf.json) пересилають запити API, перевірки стану та SignalR на `http://localhost:5080`. Підготовку бекенду й пошти описано в [інструкції локального запуску](../../../docs/integrations-and-local-stack.md).

Функціональні сторінки містяться в `src/app/features`, загальні компоненти в `src/app/shared`, а служби застосунку в `src/app/core`. Див. [довідник фронтенду](../../../docs/frontend.md).

## Перевірки

```powershell
npm run i18n:check
npm test -- --watch=false
npm run build
```

Для наскрізних тестів потрібні запущені застосунок, API і Mailpit з окремою тестовою базою. Сценарії створюють облікові записи й курси. З каталогу фронтенду перейдіть до [тестів Playwright](../../../tests/e2e).

```powershell
Set-Location ../../../tests/e2e
npm ci
npx playwright install chromium
npm test
```

Для інших локальних портів задайте `E2E_BASE_URL`, `E2E_API_URL` та `MAILPIT_URL`. Перевірки доступності окремо запускаються командою `npm run test:a11y`.
