import { expect, test } from '@playwright/test';
import { signInAdmin } from './sign-in-admin';

test('admin AI opens the linked tab, defers agent details and preserves an unsaved prompt', async ({ page }) => {
  await signInAdmin(page);
  const reads: string[] = [];
  page.on('request', request => {
    const path = new URL(request.url()).pathname;
    if (path.startsWith('/api/admin/ai/')) reads.push(path);
  });
  await page.goto('/admin/ai?tab=knowledge');
  await expect(page.locator('ll-ai-knowledge')).toBeVisible();
  expect(reads.some(path => path.includes('/agents'))).toBe(false);
  await page.getByRole('tab', { name: /Playground/ }).click();
  const draft = page.locator('#pg-template');
  await draft.fill('Local prompt draft');
  await page.getByRole('tab', { name: 'Логи та витрати' }).click();
  await expect(page).toHaveURL(/[?&]tab=logs/);
  await expect(page.locator('ll-ai-logs')).toBeVisible();
  await page.goBack();
  await expect(draft).toHaveValue('Local prompt draft');
  await page.setViewportSize({ width: 360, height: 800 });
  await page.getByRole('tab', { name: 'Звіти безпеки' }).click();
  await expect(page.locator('ll-ai-reports')).toBeVisible();
  await page.reload();
  await expect(page.getByRole('tab', { name: 'Звіти безпеки' })).toHaveAttribute('aria-selected', 'true');
});

test('lesson revisions keep the second editor draft on conflict', async ({ page, request }) => {
  const loggedIn = page.waitForResponse(response => response.url().endsWith('/api/auth/login') && response.ok());
  await signInAdmin(page);
  const { accessToken } = await (await loggedIn).json();
  const base = process.env['E2E_API_URL'] ?? new URL(page.url()).origin;
  const post = async (path: string, data: object) => {
    const response = await request.post(base + '/api/admin/' + path, {
      headers: { Authorization: 'Bearer ' + accessToken }, data,
    });
    expect(response.status()).toBe(201);
    return (await response.json()).id as string;
  };
  const course = await post('courses', {
    slug: 'editor-' + Date.now(), title: 'Block editor', summary: 'Test course', targetLanguage: 'es',
    instructionLocale: 'uk', levelScale: 'CEFR', levelCode: 'A1',
  });
  const moduleId = await post('courses/' + course + '/modules', { title: 'Intro', summary: 'Intro' });
  const lesson = await post('modules/' + moduleId + '/lessons', {
    slug: 'intro', title: 'Editor test lesson', summary: 'Introduction', theoryText: 'Theory', examplesText: 'Example',
  });
  const other = await page.context().newPage();
  const title = (tab: typeof page) => tab.locator('ll-block-fields input[id^="blk-title-"]');
  for (const tab of [page, other]) {
    await tab.goto('/admin/courses/' + course);
    await tab.getByRole('button', { name: 'Editor test lesson', exact: true }).click();
    await title(tab).fill(tab === page ? 'First' : 'Second');
  }
  for (const tab of [page, other]) {
    const saved = tab.waitForResponse(response => response.url().endsWith('/lessons/' + lesson + '/blocks'));
    await tab.getByRole('button', { name: 'Зберегти ревізію' }).click();
    expect((await saved).status()).toBe(tab === page ? 200 : 409);
  }
  await expect(title(other)).toHaveValue('Second');
  await expect(other.getByText(/Версія уроку змінилася/)).toBeVisible();
  await page.getByRole('button', { name: 'Ревізії', exact: true }).click();
  await expect(page.locator('ll-block-toolbar').getByText(/Ревізія №/).first()).toBeVisible();
  await other.close();
});
