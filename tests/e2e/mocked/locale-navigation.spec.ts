import { expect, test } from '@playwright/test';
import { learningOptions } from './learning-options';

test('keyboard tabs and localized metadata follow navigation without retaining query values', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.route('**/api/**', route => route.fulfill({ status: 401, json: {} }));
  await page.route('**/api/languages/options', route => route.fulfill({ json: learningOptions }));
  await page.goto('/?lang=en');
  await page.locator('#showcase-heading').scrollIntoViewIfNeeded();
  const tabs = page.getByRole('tab');
  await tabs.first().focus();
  await page.keyboard.press('End');
  await expect(tabs.last()).toBeFocused();
  await expect(tabs.last()).toHaveAttribute('aria-selected', 'true');
  await expect(page.getByRole('tabpanel')).toHaveAccessibleName(await tabs.last().innerText());
  await page.keyboard.press('ArrowRight');
  await expect(tabs.first()).toBeFocused();
  await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  await expect(page).toHaveTitle('Learn languages online — LangLab');
  await page.locator('a[href="/auth/login"]:visible').first().click();
  await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', /\/auth\/login$/);
  await expect(page.locator('link[rel=alternate][hreflang=uk]')).toHaveAttribute('href', /\/auth\/login\?lang=uk$/);
  await page.goto('/auth/register?lang=uk&token=example');
  await expect(page.locator('html')).toHaveAttribute('lang', 'uk');
  await expect(page).toHaveTitle(/реєстрац|акаунт|обліков|зареєстр/i);
  await expect(page.locator('link[rel=canonical]')).toHaveAttribute('href', /\/auth\/register$/);
  await expect(page.locator('link[rel=alternate]')).toHaveCount(3);
});
