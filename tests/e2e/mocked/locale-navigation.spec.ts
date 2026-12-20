import { expect, test } from '@playwright/test';
import { user } from './catalog-fixture';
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

test('onboarding describes the invalid time zone and blocks Enter until it is corrected', async ({ page }) => {
  let writes = 0;
  await page.route('**/api/**', route => {
    const respond = (json: unknown) => route.fulfill({ json });
    switch (new URL(route.request().url()).pathname) {
      case '/api/auth/refresh': return respond({ user, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z' });
      case '/api/languages/options': return respond(learningOptions);
      case '/api/me/profile':
        if (route.request().method() !== 'GET') writes++;
        return respond({ ...user, userId: user.id, version: 1, timezone: 'UTC', activeLanguageProfile: {
          goals: [], interests: [], dailyGoalPoints: 50, levelCode: 'A1', onboardingStep: 'Plan',
        } });
      default: return route.fulfill({ status: 404, json: {} });
    }
  });
  await page.goto('/app/onboarding');
  const timezone = page.locator('#onboard-tz');
  await timezone.fill('Invalid/Zone');
  await timezone.press('Enter');
  await expect(timezone).toHaveAttribute('aria-invalid', 'true');
  await expect(timezone).toHaveAccessibleDescription(/.+/);
  await timezone.fill('UTC');
  await expect(timezone).toHaveAccessibleDescription('');
  expect(writes).toBe(0);
});
