import { expect, test } from '@playwright/test';
import { user } from './catalog-fixture';
import { learningOptions } from './learning-options';

test('a checkout return waits for access, retries reads and can be reopened without charging', async ({ page }) => {
  const reads: string[] = [];
  let checkoutPosts = 0;
  let profileReads = 0;
  await page.route('**/api/**', route => {
    const url = new URL(route.request().url());
    const respond = (json: unknown, status = 200) => route.fulfill({ json, status });
    switch (url.pathname) {
      case '/api/auth/refresh': return respond({
        user: { ...user, planCode: 'free' }, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z',
      });
      case '/api/languages/options': return respond(learningOptions);
      case '/api/billing/checkout': checkoutPosts++; break;
      case '/api/me/subscription':
        reads.push(url.searchParams.get('checkoutSessionId') ?? '');
        return respond({ planCode: 'premium', status: 'Active', planSyncPending: reads.length === 1 });
      case '/api/me':
        profileReads++;
        return profileReads === 1 ? respond({}, 503) : respond({ ...user, planCode: 'premium' });
    }
    return respond({}, 404);
  });
  const success = page.getByRole('heading', { name: 'Доступ активний' });
  await page.goto('/pricing/success?session_id=cs_example');
  await expect(page.getByText('Перевіряємо підтвердження оплати й доступ…')).toBeVisible();
  await expect(success).toHaveCount(0);
  await page.getByRole('button', { name: 'Перевірити статус' }).click();
  await expect(success).toBeVisible();
  await page.reload();
  await expect(success).toBeVisible();
  expect(reads).toEqual(Array(4).fill('cs_example'));
  await page.goto('/pricing/cancel');
  await expect(page.locator('ll-pricing-result-page h1')).toBeVisible();
  await expect(success).toHaveCount(0);
  await page.goto('/pricing/success');
  await expect(page.getByText('Немає ідентифікатора платіжної сесії.')).toBeVisible();
  expect(reads).toHaveLength(4);
  expect(checkoutPosts).toBe(0);
});
