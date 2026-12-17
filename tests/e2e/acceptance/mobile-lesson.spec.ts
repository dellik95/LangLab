import { expect, test, type Page } from '@playwright/test';

const examples = [
  { target: 'desafortunadamente', translation: 'на превеликий жаль' },
  { target: 'el ferrocarril', translation: 'залізниця' },
  { target: 'el supermercado', translation: 'великий продовольчий супермаркет самообслуговування' },
];

test.use({ hasTouch: true, isMobile: true });

async function signIn(page: Page) {
  // Keep the fixture's synthetic token away from the real API.
  await page.route('**/api/**', route => route.fulfill({ status: 404, json: {} }));
  await page.route('**/api/auth/refresh', route => route.fulfill({ json: {
    accessToken: 'layout-test', expiresAtUtc: '2099-01-01T00:00:00Z',
    user: { id: 'student', roles: ['Student'], activeTargetLanguage: 'es', uiLocale: 'uk',
      displayName: 'Учень', onboardingCompleted: true },
  } }));
}

type Point = { x: number; y: number };

async function swipe(page: Page, start: Point, end: Point) {
  const session = await page.context().newCDPSession(page);
  try {
    await session.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [start] });
    for (let step = 1; step <= 8; step++) {
      const x = start.x + (end.x - start.x) * step / 8;
      const y = start.y + (end.y - start.y) * step / 8;
      await session.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x, y }] });
    }
    await session.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  } finally {
    await session.detach();
  }
}

for (const student of [false, true]) {
  for (const width of [320, 390, 768, 1024, 1366]) {
    test(`${student ? 'Student' : 'Demo'} lesson headings and word pairs fit at ${width}px`, async ({ page }) => {
      await page.setViewportSize({ width, height: 844 });
      const title = 'Іспанська вимова та словосполучення';
      const sections = [{ id: 'pronunciation', title, blocks: [{ title: 'Слова', notes: [], examples }] }];
      const lesson = { id: 'demo', lessonId: 'demo', courseSlug: 'spanish', courseTitle: 'Іспанська',
        moduleTitle: 'Вимова', title, targetLanguage: 'es', contentJson: JSON.stringify({ sections }) };
      if (student) {
        await signIn(page);
        await page.route('**/api/lessons/demo', route => route.fulfill({ json: lesson }));
      } else {
        await page.route('**/api/public/demo/languages/*', route => route.fulfill({ json: {
          code: 'es', nativeName: 'Español', publishedCoursesCount: 1, publishedLessonsCount: 1, demoLesson: lesson,
        } }));
      }
      await page.goto(student ? '/app/lessons/demo' : '/learn/spanish');
      if (!student) await page.locator('#demo-lesson').scrollIntoViewIfNeeded();
      const board = page.locator('ll-word-match-game');
      await expect(board).toBeVisible();
      const fits = () => page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth);
      expect(await fits()).toBe(true);
      const rightColumnFits = () => board.evaluate(host => {
        const container = host.parentElement!.getBoundingClientRect();
        const rows = Array.from(host.querySelectorAll('[data-right-id] button'));
        return rows.length > 0 && rows.every(button => {
          const rect = button.getBoundingClientRect();
          return rect.width > 0 && rect.left >= container.left && rect.right <= container.right + 1
            && rect.right <= document.documentElement.clientWidth + 1 && button.scrollWidth <= button.clientWidth + 1;
        });
      });
      expect(await rightColumnFits()).toBe(true);

      const card = page.locator('ll-flashcard-deck .ll-flip-scene');
      const navigation = page.locator('ll-flashcard-deck ll-button[variant="secondary"] button');
      await expect(navigation).toHaveCount(2);
      for (const button of await navigation.all()) {
        if (width < 768) await expect(button).toBeHidden();
        else await expect(button).toBeVisible();
      }
      await card.evaluate(scene => scene.addEventListener('animationstart', event => {
        if ((event as AnimationEvent).animationName === 'll-card-arrive') {
          scene.setAttribute('data-tested-offset', getComputedStyle(event.target as Element).getPropertyValue('--ll-card-offset').trim());
        }
      }));
      await card.evaluate(el => el.scrollIntoView({ block: 'center', behavior: 'instant' }));
      const rect = (await card.boundingBox())!;
      const left = { x: rect.x + rect.width * 0.25, y: rect.y + rect.height / 2 };
      const right = { x: rect.x + rect.width * 0.75, y: left.y };
      const front = card.locator('ll-target-text').first();
      await swipe(page, right, left);
      await expect(front).toHaveText(examples[1].target);
      await expect(card).toHaveAttribute('data-tested-offset', '6%');
      await expect(card).toHaveAttribute('aria-pressed', 'false');
      await swipe(page, left, right);
      await expect(front).toHaveText(examples[0].target);
      await expect(card).toHaveAttribute('data-tested-offset', '-6%');
      await card.tap();
      await expect(card).toHaveAttribute('aria-pressed', 'true');
      const heading = page.locator('#handbook-pronunciation h2');
      expect(await heading.evaluate(el => el.scrollWidth <= el.clientWidth + 1)).toBe(true);
      const labels = board.locator('ll-target-text, [data-right-id] button > span:first-child');
      expect(await labels.evaluateAll(els => els.every(el => el.scrollWidth <= el.clientWidth + 1))).toBe(true);
      await board.evaluate(el => el.querySelector('[data-left-port]')!.scrollIntoView({ block: 'center', behavior: 'instant' }));
      const start = (await board.locator('[data-left-port="1"]').boundingBox())!;
      const end = (await board.locator('[data-right-port="1"]').boundingBox())!;
      expect(end.x + end.width).toBeLessThanOrEqual(width);
      await swipe(page, { x: start.x + start.width / 2, y: start.y + start.height / 2 },
        { x: end.x + end.width / 2, y: end.y + end.height / 2 });
      await expect(board.locator('[data-right-id="1"] button')).toBeDisabled();
      await expect(board.locator('path[marker-end="url(#ll-match-arrow-matched)"]')).toHaveCount(1);
      for (const { target, translation } of examples.slice(1)) {
        const source = board.getByRole('button', { name: target, exact: true });
        const answer = board.getByRole('button', { name: translation, exact: true });
        await source.tap();
        await expect(source).toHaveAttribute('aria-pressed', 'true');
        await answer.tap();
        await expect(answer).toBeDisabled();
      }
      await expect(board.locator('[data-right-id] button:disabled')).toHaveCount(examples.length);
      expect(await rightColumnFits()).toBe(true);
      expect(await fits()).toBe(true);
    });
  }
}
test('lesson navigation and completed trainer answers survive a reload', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 900 });
  await signIn(page);
  const sentences = ['Me llamo Ana', 'Soy de Madrid'];
  const terms = [...sentences, ...Array.from({ length: 13 }, (_, i) => `palabra ${i + 1}`)];
  const cards = terms.map((target, i) => ({ target, translation: `Переклад ${i + 1}` }));
  const contentJson = JSON.stringify({ sections: [
    { id: 'intro', title: 'Вступ', blocks: [{ title: 'Слова', notes: [], examples: cards }] },
  ] });
  // The fifteenth term is already studied, but falls outside the displayed deck.
  let stateJson = JSON.stringify({ studiedWords: terms.slice(1) });
  await page.route('**/api/lessons/demo', route => route.fulfill({ json: {
    id: 'demo', courseSlug: 'spanish', title: 'Урок', targetLanguage: 'es', contentJson,
    progress: { stateJson, isCompleted: false, progressPercent: 0 },
  } }));
  await page.route('**/api/lessons/demo/progress', route => {
    stateJson = route.request().postDataJSON().stateJson;
    return route.fulfill({ json: { stateJson } });
  });
  await page.goto('/app/lessons/demo');
  const deck = page.locator('ll-flashcard-deck');
  const outline = page.locator('aside nav button').filter({ hasText: '🃏' });
  await expect(deck).toContainText('✓ 13 / 14');
  await expect(outline).not.toContainText('✓');
  await deck.locator('ll-button[variant="primary"] button').click();
  await expect(outline).toContainText('✓');

  const board = page.locator('ll-word-match-game');
  for (const [index, term] of terms.slice(0, 5).entries()) {
    await board.getByRole('button', { name: term, exact: true }).click();
    await board.locator(`[data-right-id="${index + 1}"] button`).click();
  }
  const builder = page.locator('ll-sentence-builder');
  for (const [index, sentence] of sentences.entries()) {
    await builder.getByRole('button', { name: String(index + 1), exact: true }).click();
    for (const word of sentence.split(' ')) {
      await builder.getByRole('button', { name: word, exact: true }).click();
    }
    await builder.locator('ll-button[variant="primary"] button').click();
  }
  await expect.poll(() => JSON.parse(stateJson).sentenceGameDone).toBe(true);
  await page.reload();
  await expect(outline).toContainText('✓');
  await expect(board.locator('[data-right-id] button:disabled')).toHaveCount(5);
  await expect(board.locator('path[marker-end="url(#ll-match-arrow-matched)"]')).toHaveCount(5);
  await expect(builder.locator('ll-badge')).toHaveText('2 / 2');
  for (const [index, sentence] of sentences.entries()) {
    await builder.getByRole('button', { name: '✓', exact: true }).nth(index).click();
    await expect(builder.locator('.border-dashed button')).toHaveText(sentence.split(' '));
    await expect(builder).toContainText(`✓ ¡Correcto! ${sentence}`);
  }
  await board.locator('ll-button button').click();
  await expect(board.locator('[data-right-id] button:disabled')).toHaveCount(0);
});

test('resetting trainers reopens a completed lesson and wrong attempts survive reload without credit', async ({ page }) => {
  await signIn(page);
  const examples = [
    { target: 'Me llamo Ana', translation: 'Мене звати Ана' },
    { target: 'Soy de Madrid', translation: 'Я з Мадрида' },
    { target: 'hola', translation: 'привіт' },
  ];
  const contentJson = JSON.stringify({ sections: [
    { id: 'intro', title: 'Вступ', blocks: [{ title: 'Слова', notes: [], examples }] },
  ] });
  let progress = {
    isCompleted: true, progressPercent: 100,
    stateJson: JSON.stringify({ completedSections: ['intro'], matchGameDone: true, sentenceGameDone: true }),
  };
  await page.route('**/api/lessons/demo', route => route.fulfill({ json: {
    id: 'demo', courseSlug: 'spanish', title: 'Урок', targetLanguage: 'es', contentJson, progress,
    completedLessonIds: progress.isCompleted ? ['demo'] : [],
  } }));
  await page.route('**/api/lessons/demo/progress', route => {
    progress = route.request().postDataJSON();
    return route.fulfill({ json: progress });
  });
  await page.goto('/app/lessons/demo');
  const board = page.locator('ll-word-match-game');
  const builder = page.locator('ll-sentence-builder');
  await expect(board.locator('ll-badge')).toHaveText('3 / 3');
  await expect(page.locator('#handbook-games h3 + ll-badge')).toHaveCount(2);
  await board.locator('ll-button button').click();
  await expect.poll(() => progress.progressPercent).toBe(67);
  expect(progress.isCompleted).toBe(false);
  await expect(builder.locator('ll-badge')).toHaveText('2 / 2');
  await builder.locator('ll-button[variant="ghost"] button').click();
  await expect.poll(() => progress.progressPercent).toBe(33);
  await page.reload();
  await expect(board.locator('ll-badge')).toHaveText('0 / 3');
  await expect(builder.locator('ll-badge')).toHaveText('0 / 2');
  await expect(page.locator('#handbook-games h3 + ll-badge')).toHaveCount(0);
  await board.getByRole('button', { name: 'hola', exact: true }).click();
  await board.locator('[data-right-id="1"] button').click();
  await builder.getByRole('button', { name: 'Ana', exact: true }).click();
  await builder.locator('ll-button[variant="primary"] button').click();
  await expect.poll(() => JSON.parse(progress.stateJson).sentenceAttempt?.answers[0]?.feedback).toBe('wrong');
  await page.reload();
  await expect(board.locator('path[marker-end="url(#ll-match-arrow-wrong)"]')).toHaveCount(1);
  await expect(builder.locator('.border-dashed button')).toHaveText(['Ana']);
  await expect(builder).toContainText('Спробуйте ще раз');
  expect(progress.progressPercent).toBe(33);
  await board.locator('ll-button button').click();
  await builder.locator('ll-button[variant="ghost"] button').click();
  await expect.poll(() => Object.keys(JSON.parse(progress.stateJson).sentenceAttempt.answers)).toEqual([]);
  await page.reload();
  await expect(board.locator('path[marker-end="url(#ll-match-arrow-wrong)"]')).toHaveCount(0);
  await expect(builder.locator('.border-dashed button')).toHaveCount(0);
  expect(progress.progressPercent).toBe(33);
});

test('practice keeps the translation column inside the exercise after pairing on a phone', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 844 });
  await signIn(page);
  const { target, translation } = examples[2];
  await page.route('**/api/exercise-sessions/mobile', route => route.fulfill({ json: {
    sessionId: 'mobile', mode: 'matching', status: 'InProgress', currentItemIndex: 0, totalItems: 1,
    answeredItems: 0, items: [{ sessionItemId: 'pair', lastFeedback: null, prompt: {
      type: 'Matching', levelCode: 'A1', targetLanguage: 'es', prompt: 'З’єднай пари',
      payload: { leftItems: [target], rightItems: [translation] },
    } }],
  } }));
  await page.goto('/app/practice/session/mobile');
  const left = page.getByRole('button').filter({ has: page.getByText(target, { exact: true }) });
  const right = page.getByRole('button', { name: translation, exact: true });
  await left.tap();
  await right.tap();
  await expect(left).toContainText(translation);
  const leftBox = (await left.boundingBox())!;
  const rightBox = (await right.boundingBox())!;
  const card = (await right.locator('xpath=ancestor::ll-card[1]').boundingBox())!;
  expect(rightBox.x).toBeGreaterThanOrEqual(leftBox.x + leftBox.width);
  expect(rightBox.x + rightBox.width).toBeLessThanOrEqual(Math.min(card.x + card.width, 320));
  expect(await right.evaluate(button => button.scrollWidth <= button.clientWidth + 1)).toBe(true);
});
