import { expect, test, type Page } from '@playwright/test';
import { user } from './catalog-fixture';
import { learningOptions } from './learning-options';

const exercise = [
  { id: 'one', prompt: 'First prompt', solution: 'uno' },
  { id: 'two', prompt: 'Second prompt', solution: 'dos' },
];
const contentJson = JSON.stringify({ sections: [], practice: { gaps: exercise, translations: exercise, words: [] } });
async function lessons(page: Page, failure?: number, content = contentJson) {
  const progress = new Map<string, { eventId: string; stateJson: string }>();
  const writes: string[] = [];
  await page.route('**/api/**', route => {
    const path = new URL(route.request().url()).pathname;
    const respond = (json: unknown, status = 200) => route.fulfill({ json, status });
    if (path === '/api/auth/refresh') return respond({
      user: { ...user, entitlements: {} }, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z',
    });
    if (path === '/api/languages/options') return respond(learningOptions);
    if (path === '/api/me/rewards/summary') return respond({ targetLanguage: 'es', totalXp: 0 });
    if (/^\/api\/me\/lessons\/(a|b)\/position$/.test(path) && route.request().method() === 'PATCH') {
      return respond({ dailyGoalBonusXp: 0 });
    }
    if (path.endsWith('/vocabulary')) return respond([]);
    const match = path.match(/^\/api\/lessons\/(a|b)(\/progress)?$/);
    if (!match) return respond({}, 404);
    const [, id, save] = match;
    if (save) {
      const body = route.request().postDataJSON();
      writes.push(body.eventId);
      if (failure && writes.length === 1) return respond({}, failure);
      progress.set(id, body);
      return respond({ ...body, lessonId: id });
    }
    return respond({ id, title: 'Lesson ' + id, courseSlug: 'es', courseTitle: 'Course', targetLanguage: 'es',
      contentJson: content, progress: progress.get(id) ?? null, previousLessonId: id === 'b' ? 'a' : null,
      nextLessonId: id === 'a' ? 'b' : null, syllabus: [], completedLessonIds: [] });
  });
  await page.goto('/app/lessons/a');
  return { progress, writes };
}

test('leaving immediately saves the last input against the original lesson and checks each exercise once', async ({ page }) => {
  const { progress } = await lessons(page);
  const firstGap = page.getByRole('tabpanel', { name: /Пропуски/ }).getByRole('textbox').first();
  await firstGap.fill('uno');
  await page.locator('a[href="/app/lessons/b"]').first().click();
  await expect(firstGap).toHaveValue('');
  await expect.poll(() => progress.has('a')).toBeTruthy();
  expect(progress.has('b')).toBe(false);
  await page.locator('a[href="/app/lessons/a"]').first().click();
  await expect(firstGap).toHaveValue('uno');
  for (const name of [/Пропуски/, /Переклад/]) {
    const tab = page.getByRole('tab', { name });
    await tab.click();
    await expect(tab).toHaveAttribute('aria-selected', 'true');
    const panel = page.getByRole('tabpanel', { name });
    const fields = panel.getByRole('textbox');
    await fields.first().fill('uno');
    await fields.last().fill('bad');
    const check = panel.getByRole('button', { name: 'Перевірити', exact: true });
    await expect(check).toHaveCount(1);
    await check.click();
    await expect(fields.last()).toHaveAttribute('aria-invalid', 'true');
    await fields.last().fill('dos');
    await check.click();
    await expect(panel.getByRole('status')).toContainText('Правильно 2 з 2');
  }
  await expect.poll(() => JSON.parse(progress.get('a')!.stateJson)).toMatchObject({
    gapSolved: [0, 1], translationSolved: [0, 1],
  });
});

for (const status of [403, 503]) {
  test('a ' + status + ' without offline rights is visible and retry preserves the event ID', async ({ page }) => {
    const { writes } = await lessons(page, status);
    await page.locator('ll-handbook-prompts input').first().fill('uno');
    const alert = page.getByRole('alert').filter({ hasText: 'Не вдалося зберегти прогрес' });
    await expect(alert).toHaveCount(1);
    await expect(alert).toBeVisible();
    await expect(page.getByText('Прогрес збережено')).toHaveCount(0);
    await page.locator('ll-lesson-player-page').getByRole('button', { name: 'Спробувати ще раз' }).first().click();
    await expect(page.getByText('Прогрес збережено')).toBeVisible();
    expect(writes).toEqual([writes[0], writes[0]]);
  });
}

test('lesson tabs, word menu and character palette work entirely from the keyboard', async ({ page }) => {
  const specialChars = ['ñ', 'á', 'é', 'í', 'ó', 'ú', 'ü', '¿', '¡'];
  await lessons(page, undefined, JSON.stringify({
    ...JSON.parse(contentJson),
    mission: { prompt: 'Write', criteria: [] },
    sections: [{ id: 'welcome', title: 'Greetings', blocks: [
      { title: 'Examples', notes: [], examples: [{ target: 'Hola Ana', translation: 'Вітаю, Ано' }] },
    ] }],
  }));
  const tabs = page.locator('ll-handbook-practice').getByRole('tab');
  await expect(tabs.and(page.locator('[tabindex="0"]'))).toHaveCount(1);
  await tabs.first().press('End');
  await expect(tabs.last()).toBeFocused();
  await expect(tabs.last()).toHaveAttribute('aria-selected', 'true');
  await page.keyboard.press('Home');
  await expect(tabs.first()).toBeFocused();
  await expect(tabs.first()).toHaveAttribute('aria-selected', 'true');
  await page.keyboard.press('Tab');
  await expect(page.getByRole('tabpanel', { name: /Пропуски/ })).toBeFocused();

  const card = page.locator('ll-flashcard-deck .ll-flip-scene');
  await expect(card.getByRole('button')).toHaveCount(0);
  await expect(card).not.toHaveAccessibleName(/Вітаю, Ано/);
  await card.press('Space');
  await expect(card).toHaveAccessibleName(/Вітаю, Ано/);
  await page.keyboard.press('Tab');
  await expect(page.locator('ll-flashcard-deck button[aria-pressed]')).toBeFocused();
  await expect(card).toHaveAttribute('aria-pressed', 'true');

  const phrase = page.locator('ll-handbook-theory ll-interactive-text').first();
  await expect(phrase).toHaveAttribute('lang', 'es');
  await expect(phrase).toHaveAttribute('dir', 'ltr');
  const words = phrase.getByRole('button');
  const menu = page.getByRole('menu');
  await words.first().press('Enter');
  await expect(menu.locator(':focus')).toHaveCount(1);
  await page.keyboard.press('ArrowUp');
  await expect(menu.getByRole('menuitem').last()).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(menu.getByRole('menuitem').first()).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(menu).toBeHidden();
  await expect(words.first()).toBeFocused();
  await page.keyboard.press('Space');
  await expect(menu.locator(':focus')).toHaveCount(1);
  await page.keyboard.press('Tab');
  await expect(menu).toBeHidden();
  await expect(words.nth(1)).toBeFocused();

  const input = page.locator('#lesson-mission-writing');
  await input.fill('ab');
  await input.press('ArrowLeft');
  const toolbar = page.getByRole('toolbar');
  for (const [index, ch] of specialChars.entries()) {
    await page.keyboard.press('Tab');
    if (index) await page.keyboard.press('ArrowRight');
    await expect(toolbar.getByRole('button', { name: ch, exact: true })).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(input).toBeFocused();
  }
  await expect(input).toHaveValue('a' + specialChars.join('') + 'b');
});
