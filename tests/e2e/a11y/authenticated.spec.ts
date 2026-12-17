import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { signInAdmin } from '../acceptance/sign-in-admin';

const routes = [
  '/app', '/app/progress', '/app/practice', '/app/practice/mistakes', '/app/learning-path',
  '/app/vocabulary', '/app/ai-tutor', '/app/profile', '/admin/courses', '/admin/users',
];

for (const theme of ['Light', 'Dark'] as const) {
  test('Authenticated student and admin pages pass WCAG 2.1 AA in ' + theme, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await signInAdmin(page);
    await page.evaluate((t) => {
      localStorage.setItem('langlab.theme', t);
      document.documentElement.setAttribute('data-theme', t.toLowerCase());
    }, theme);

    for (const routePath of routes) {
      await page.goto(routePath, { waitUntil: 'networkidle' });
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme.toLowerCase());
      await expect(page.locator('h1').first()).toBeVisible();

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
  });
}
