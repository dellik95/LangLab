import { expect, test } from '@playwright/test';

test('admin publishes, finds and edits a shared translation', async ({ page }) => {
  const text = `translation-e2e-${Date.now()}`;
  await page.goto('/auth/login');
  await page.locator('#login-email').fill(process.env['E2E_ADMIN_EMAIL'] ?? 'admin@langlab.local');
  await page.locator('#login-password').fill(process.env['E2E_ADMIN_PASSWORD'] ?? 'Admin_Dev_Pass123!');
  await page.locator('button[type="submit"]').click();
  await expect(page).not.toHaveURL(/auth\/login/);
  await page.goto('/admin/ai');
  await page.getByRole('tab', { name: 'Переклади' }).click();
  await page.getByText('Додати загальнодоступний навчальний переклад', {exact: true}).click();
  await page.getByLabel('Вихідний текст', {exact: true}).fill(text);
  await page.getByLabel('Переклад', {exact: true}).fill('Перший переклад');
  await page.getByRole('button', {name: 'Додати', exact: true}).click();
  await expect(page.getByRole('status')).toContainText('Навчальний переклад додано');
  await page.getByLabel('Пошук', {exact: true}).fill(text);
  await page.getByRole('button', {name: 'Знайти'}).click();
  await page.getByRole('button', {name: new RegExp(text)}).click();
  await page.getByLabel('Текст редакції', {exact: true}).fill('Уточнений переклад');
  await page.getByRole('button', {name: 'Зберегти редакцію'}).click();
  await expect(page.getByRole('button', {name: new RegExp(text)})).toContainText('Уточнений переклад');
  await page.getByRole('button', {name: new RegExp(text)}).click();
  await expect(page.getByText(/· Перший переклад/)).toBeVisible();
  page.once('dialog', dialog => dialog.accept());
  await page.getByRole('button', {name: 'Видалити', exact: true}).click();
  await expect(page.getByText('Перекладів не знайдено.')).toBeVisible();
});
