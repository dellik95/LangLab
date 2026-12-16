import { learningOptions } from '../mocked/learning-options';
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';

const PUBLIC_ROUTES = [
  '/',
  '/courses',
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

  const spanishSample = page.locator('[lang="es"]').first();
  await expect(spanishSample).toBeVisible();
});
