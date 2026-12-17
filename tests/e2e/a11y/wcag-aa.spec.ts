import { learningOptions } from '../mocked/learning-options';
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';

const PUBLIC_ROUTES = [
  '/',
  '/courses',
  '/pricing',
  '/auth/login',
  '/auth/register',
  '/auth/forgot-password',
  '/legal/privacy',
  '/legal/terms',
] as const;

const LOCALES = ['uk', 'en'] as const;

test.use({ serviceWorkers: 'block' });

test.beforeEach(async ({ page }) => {
  await page.route('**/api/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/languages/options') return route.fulfill({ json: learningOptions });
    if (path === '/api/auth/refresh') return route.fulfill({ status: 401, json: {} });
    if (path === '/api/billing/status') {
      return route.fulfill({ json: { paymentsEnabled: true, teamContactEmail: 'test@example.com' } });
    }
    if (path === '/api/billing/plans') {
      return route.fulfill({ json: [
        { code: 'free', name: 'Free', monthlyPriceCents: 0 },
        { code: 'pro', name: 'Pro', monthlyPriceCents: 999, monthlyTokensPerAgent: 100000 },
        { code: 'ultra', name: 'Ultra', monthlyPriceCents: 1999, monthlyTokensPerAgent: 300000 },
        { code: 'team', name: 'Team', requiresQuote: true, monthlyTokensPerAgent: 500000 },
      ].map(plan => ({ ...plan, currency: 'EUR', entitlements: {} })) });
    }
    if (path === '/api/courses') {
      return route.fulfill({ json: { items: [], page: 1, totalPages: 1, totalCount: 0 } });
    }
    return route.fulfill({ status: 404, json: { detail: 'Unexpected request: ' + path } });
  });
});

for (const theme of ['Light', 'Dark'] as const) {
  for (const locale of LOCALES) {
    test.describe(`WCAG 2.1 AA Automated Audit (${locale}, ${theme})`, () => {
      for (const routePath of PUBLIC_ROUTES) {
        test(`${routePath} has zero critical/serious axe violations`, async ({ page }) => {
          await page.addInitScript(({ loc, mode }) => {
            localStorage.setItem('langlab.uiLocale', loc);
            localStorage.setItem('langlab.theme', mode);
          }, { loc: locale, mode: theme });

          await page.goto(routePath, { waitUntil: 'networkidle' });
          await expect(page.locator('html')).toHaveAttribute('lang', locale);

          await expect(page.locator('html')).toHaveAttribute('data-theme', theme.toLowerCase());
          await expect(page.locator('ll-locale-switcher button[aria-pressed="true"]').first()).toHaveText(locale.toUpperCase());
          if (routePath === '/') {
            await page.locator('#showcase-heading').scrollIntoViewIfNeeded();
            await expect(page.getByRole('tab', { selected: true })).toHaveText(
              locale === 'uk' ? 'Плеєр уроку' : 'Lesson Player',
            );
          }
          if (routePath === '/pricing') {
            const cards = page.locator('article');
            await expect(cards).toHaveCount(4);
            await expect(cards.nth(2)).toContainText('Ultra');
            await expect(cards.last().getByRole('link')).toHaveAttribute('href', 'mailto:test@example.com');
            await expect(cards.last().getByRole('button')).toHaveCount(0);
          }
          if (routePath === '/courses') {
            await expect(page.locator('ll-pill-filter button[aria-pressed="true"]').first()).toBeVisible();
          }

          const selected = page.locator('.ll-choice:is([aria-pressed="true"], [aria-selected="true"]):visible');
          for (const choice of await selected.all()) {
            await expect(choice).toHaveCSS('text-decoration-line', 'underline');
          }

          const results = await new AxeBuilder({ page })
            .withTags(['wcag2a', 'wcag2aa', 'wcag21aa'])
            .analyze();

          const blocking = results.violations.filter(
            (v) => v.impact === 'critical' || v.impact === 'serious',
          );

          expect(
            blocking,
            blocking.map((v) => `[${v.impact}] ${v.id}: ${v.help} (${v.nodes.length} nodes)`).join('\n'),
          ).toEqual([]);

          if (routePath === '/' || routePath === '/courses') {
            await page.keyboard.press('Tab');
            for (const choice of await selected.all()) {
              await choice.focus();
              await expect(choice).toHaveCSS('outline-style', 'solid');
              await choice.hover();
              await expect(choice).toHaveCSS('text-decoration-thickness', '2px');
            }
          }
        });
      }
    });
  }
}

test('Landing page has working skip-to-content link and target-language Spanish markup', async ({ page }) => {
  await page.goto('/', { waitUntil: 'networkidle' });

  await page.keyboard.press('Tab');
  const skipLink = page.locator('a[href="#main-content"]').first();
  await expect(skipLink).toBeFocused();

  await page.keyboard.press('Enter');
  await expect(page.locator('#main-content')).toBeFocused();
  const spanishSample = page.locator('ll-target-text [lang="es"][dir="ltr"]').first();
  await expect(spanishSample).toBeVisible();
});

test('public navigation traps focus, releases it at desktop width and skips within the current route', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 480 });
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/courses');
  const toggle = page.locator('button[aria-expanded]:visible').first();
  await expect(toggle).toBeVisible();
  await page.keyboard.press('Tab');
  await expect(page.locator('a[href="#main-content"]')).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.locator('#main-content')).toBeFocused();
  await expect(page).toHaveURL(/\/courses$/);
  await toggle.press('Enter');
  const nav = page.locator('#public-mobile-nav');
  await expect(nav.locator(':focus')).toHaveCount(1);
  await page.keyboard.press('Shift+Tab');
  await expect(nav.getByRole('link').last()).toBeFocused();
  await page.keyboard.press('Tab');
  await expect(nav.locator(':focus')).toHaveCount(1);
  await page.keyboard.press('Escape');
  await expect(toggle).toBeFocused();
  await toggle.press('Space');
  await expect(nav).toBeVisible();
  await page.setViewportSize({ width: 1280, height: 800 });
  await expect(nav).toHaveCount(0);
  const locale = page.locator('ll-locale-switcher:visible');
  for (const language of ['en', 'uk']) {
    const button = locale.getByRole('button', { name: language.toUpperCase() });
    await button.press('Enter');
    await expect(page.locator('html')).toHaveAttribute('lang', language);
    await expect(button).toHaveAttribute('aria-pressed', 'true');
    await expect(button).toHaveCSS('outline-style', 'solid');
    expect(await button.evaluate(el => parseFloat(getComputedStyle(el).transitionDuration))).toBeLessThan(0.001);
  }
});

for (const [path, fields] of [
  ['login', ['login-email', 'login-password']],
  ['register', ['reg-name', 'reg-email', 'reg-password', 'reg-confirm-password', 'reg-consent']],
] as const) {
  test(path + ' links invalid fields to their descriptions after submit', async ({ page }) => {
    await page.goto('/auth/' + path);
    await page.locator('form button[type=submit]').press('Enter');
    for (const id of fields) {
      const field = page.locator('#' + id);
      await expect(field).toHaveAttribute('aria-invalid', 'true');
      await expect(field).toHaveAttribute('aria-describedby', id + '-error');
      await expect(field).toHaveAccessibleDescription(/.+/);
    }
    const email = page.locator('input[type=email]');
    await email.fill('test@example.com');
    await expect(email).not.toHaveAttribute('aria-invalid', 'true');
    await expect(email).toHaveAccessibleDescription('');
  });
}
