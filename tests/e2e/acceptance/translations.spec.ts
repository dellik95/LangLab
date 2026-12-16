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
  await expect(page.locator('ll-standard-translation-form ll-translation-feedback').getByRole('status')).toContainText('Навчальний переклад додано');
  await page.getByLabel('Пошук', {exact: true}).fill(text);
  await page.getByRole('button', {name: 'Знайти'}).click();
  await page.getByRole('button', {name: new RegExp(text)}).click();
  const other = await page.context().newPage();
  await other.goto('/admin/ai');
  await other.getByRole('tab', { name: 'Переклади' }).click();
  await other.getByLabel('Пошук', { exact: true }).fill(text);
  await other.getByRole('button', { name: 'Знайти' }).click();
  await other.getByRole('button', { name: new RegExp(text) }).click();
  const draft = other.getByLabel('Текст редакції', { exact: true });
  await draft.fill('Інша редакція');
  await page.getByLabel('Текст редакції', {exact: true}).fill('Уточнений переклад');
  await page.getByRole('button', {name: 'Зберегти редакцію'}).click();
  await expect(page.getByRole('button', {name: new RegExp(text)})).toContainText('Уточнений переклад');
  await page.getByRole('button', {name: new RegExp(text)}).click();
  await expect(page.locator('ll-translation-history p').filter({ hasText: 'Перший переклад' })).toBeVisible();

  await other.getByRole('button', { name: 'Зберегти редакцію' }).click();
  await expect(other.getByText(/Запис змінився/)).toBeVisible();
  await other.getByRole('button', { name: 'Оновити результати' }).click();
  await expect(other.getByText(/Актуальний переклад/)).toContainText('Уточнений переклад');
  await other.getByRole('button', { name: /Застосувати актуальну версію/ }).click();
  await expect(draft).toHaveValue('Інша редакція');
  await other.getByRole('button', { name: 'Знайти' }).click();
  await other.getByRole('button', { name: new RegExp(text) }).click();
  await expect(draft).toHaveValue('Інша редакція');
  await other.close();


  const remove = page.getByRole('button', { name: 'Видалити', exact: true });
  const dialog = page.getByRole('dialog');
  await remove.click();
  await dialog.getByRole('button', { name: 'Скасувати' }).click();
  await expect(dialog).toBeHidden();
  await expect(remove).toBeFocused();
  await remove.click();
  await dialog.getByRole('button', { name: 'Видалити', exact: true }).click();
  await expect(page.getByText('Перекладів не знайдено.')).toBeVisible();
});
