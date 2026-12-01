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

for (const locale of LOCALES) {
  test.describe(`WCAG 2.1 AA Automated Audit (${locale})`, () => {
    for (const routePath of PUBLIC_ROUTES) {
      test(`${routePath} has zero critical/serious axe violations`, async ({ page }) => {
        await page.addInitScript((loc) => {
          localStorage.setItem('langlab.uiLocale', loc);
        }, locale);

        await page.goto(routePath, { waitUntil: 'networkidle' });
        await expect(page.locator('html')).toHaveAttribute('lang', locale);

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
      });
    }
  });
}

test('Landing page has working skip-to-content link and target-language Spanish markup', async ({ page }) => {
  await page.goto('/', { waitUntil: 'networkidle' });

  await page.keyboard.press('Tab');
  const skipLink = page.locator('a[href="#main-content"]').first();
  await expect(skipLink).toBeFocused();

  const spanishSample = page.locator('[lang="es"]').first();
  await expect(spanishSample).toBeVisible();
});

test('Dark theme passes WCAG 2.1 AA audit on landing and public catalog', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('langlab.uiLocale', 'uk');
    localStorage.setItem('langlab.theme', 'Dark');
  });

  for (const routePath of ['/', '/courses']) {
    await page.goto(routePath, { waitUntil: 'networkidle' });
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');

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
  }
});

test('Authenticated Student Dashboard and Progress page pass WCAG 2.1 AA in Light and Dark themes', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('langlab.uiLocale', 'uk');
  });

  await page.goto('/auth/login', { waitUntil: 'networkidle' });
  await page.getByLabel(/пошта|email/i).fill('admin@langlab.local');
  await page.locator('input[type="password"]').fill('Admin_Dev_Pass123!');
  await page.locator('button[type="submit"]').click();
  await page.waitForURL(/\/app(\/.*)?$/, { timeout: 15000 });

  for (const theme of ['Light', 'Dark'] as const) {
    await page.evaluate((t) => {
      localStorage.setItem('langlab.theme', t);
      document.documentElement.setAttribute('data-theme', t.toLowerCase());
    }, theme);

    for (const routePath of ['/app', '/app/progress', '/app/practice', '/app/practice/mistakes', '/app/learning-path', '/app/vocabulary', '/app/ai-tutor', '/app/profile']) {
      await page.goto(routePath, { waitUntil: 'networkidle' });
      await page.waitForSelector('h1', { timeout: 10000 });

      const results = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21aa'])
        .analyze();

      const blocking = results.violations.filter(
        (v) => v.impact === 'critical' || v.impact === 'serious',
      );
      expect(
        blocking,
        `[${theme}] ${routePath}: ` +
          blocking.map((v) => `[${v.impact}] ${v.id}: ${v.help} (${v.nodes.length} nodes)`).join('\n'),
      ).toEqual([]);
    }
  }
});
