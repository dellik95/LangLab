import { expect, test } from '@playwright/test';
import { signInAdmin } from './sign-in-admin';

test('admin publishes, finds and edits a shared translation', async ({ page }) => {
  const text = `translation-e2e-${Date.now()}`;
  await signInAdmin(page);
  await page.goto('/admin/ai');
  await page.getByRole('tab', { name: 'Переклади' }).click();
  await page.locator('ll-standard-translation-form').getByRole('button', { name: 'Додати' }).click();
  const add = page.getByRole('dialog', { name: 'Додати загальнодоступний навчальний переклад' });
  await add.getByRole('textbox', { name: 'Вихідний текст', exact: true }).fill(text);
  await add.getByRole('textbox', { name: 'Переклад', exact: true }).fill('Перший переклад');
  await add.getByRole('button', { name: 'Додати', exact: true }).click();
  await expect(add.locator('ll-translation-feedback').getByRole('status')).toContainText('Навчальний переклад додано');
  await add.getByRole('button', { name: 'Закрити' }).click();
  await expect(add).toBeHidden();

  const learner = await page.context().newPage();
  const translation = learner.waitForResponse(response =>
    response.url().endsWith('/api/ai/translations') && response.request().method() === 'POST');
  await learner.goto('/app/ai/translator?' + new URLSearchParams({ text, from: 'es', to: 'uk' }));
  const response = await translation;
  expect(response.request().postDataJSON()).toMatchObject({
    sourceLanguage: 'es', targetLanguage: 'uk', instructionLocale: 'uk', operation: 'plain',
  });
  expect(await response.json()).toMatchObject({ provider: 'Manual', translation: 'Перший переклад' });
  await expect(learner.locator('ll-translator-workspace-card p[lang="uk"]')).toContainText('Перший переклад');
  await learner.close();

  await page.getByLabel('Пошук', {exact: true}).fill(text);
  await page.getByRole('button', {name: 'Знайти'}).click();
  await page.getByRole('button', {name: new RegExp(text)}).click();
  const other = await page.context().newPage();
  await other.goto('/admin/ai');
  await other.getByRole('tab', { name: 'Переклади' }).click();
  await other.getByLabel('Пошук', { exact: true }).fill(text);
  await other.getByRole('button', { name: 'Знайти' }).click();
  await other.getByRole('button', { name: new RegExp(text) }).click();
  const editor = other.getByRole('dialog', { name: 'Текст редакції' });
  const draft = editor.getByRole('textbox', { name: 'Текст редакції', exact: true });
  await draft.fill('Інша редакція');
  await page.getByRole('textbox', { name: 'Текст редакції', exact: true }).fill('Уточнений переклад');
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
  await editor.getByRole('button', { name: 'Закрити' }).click();
  await expect(editor).toBeHidden();
  await other.getByRole('button', { name: 'Знайти' }).click();
  await other.getByRole('button', { name: new RegExp(text) }).click();
  await expect(draft).toHaveValue('Інша редакція');
  await other.close();

  const remove = page.getByRole('button', { name: 'Видалити', exact: true });
  const dialog = page.getByRole('dialog', { name: 'Видалити', exact: true });
  await remove.click();
  await dialog.getByRole('button', { name: 'Скасувати' }).click();
  await expect(dialog).toBeHidden();
  await expect(remove).toBeFocused();
  await remove.click();
  await expect(dialog).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();
  await expect(remove).toBeFocused();
  await remove.click();
  await dialog.getByRole('button', { name: 'Видалити', exact: true }).click();
  await expect(page.getByText('Перекладів не знайдено.')).toBeVisible();
});
