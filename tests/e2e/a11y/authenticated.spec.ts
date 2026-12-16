import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';

test('Authenticated Student Dashboard and Progress page pass WCAG 2.1 AA in Light and Dark themes', async ({ page }) => {
  await page.addInitScript(() => {
    localStorage.setItem('langlab.uiLocale', 'uk');
  });

  await page.goto('/auth/login', { waitUntil: 'networkidle' });
  await page.getByLabel(/пошта|email/i).fill(process.env['E2E_ADMIN_EMAIL'] ?? 'admin@langlab.local');
  await page.locator('input[type="password"]').fill(process.env['E2E_ADMIN_PASSWORD'] ?? 'Admin_Dev_Pass123!');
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
