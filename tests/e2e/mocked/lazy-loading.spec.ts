import { expect, test, type Page } from '@playwright/test';
import { readFileSync } from 'node:fs';
import { user } from './catalog-fixture';
import { learningOptions } from './learning-options';

type Output = {
  entryPoint?: string;
  imports: { path: string; kind: string; external?: boolean }[];
  inputs: Record<string, unknown>;
};
const { outputs }: { outputs: Record<string, Output> } = JSON.parse(readFileSync('../../src/frontend/langlab-web/dist/langlab-web/browser-stats.json', 'utf8'));

function observe(page: Page) {
  const sources = new Set<string>();
  const requests: string[] = [];
  page.on('request', request => {
    const path = new URL(request.url()).pathname;
    requests.push(path);
    for (const file of Object.keys(outputs[path.slice(1)]?.inputs ?? {})) {
      if (file.startsWith('src/app/')) sources.add(file.split('/').pop()!);
    }
  });
  return { requests, sources };
}

test('loads only the requested language and defers the landing demo until it is visible', async ({ page }) => {
  const { requests, sources } = observe(page);
  await page.route('**/api/**', route => route.fulfill({ status: 401, json: {} }));
  await page.route('**/api/languages/options', route => route.fulfill({ json: learningOptions }));
  await page.setViewportSize({ width: 1366, height: 480 });
  await page.goto('/?lang=en');
  await expect(page.locator('ll-landing-page')).toBeVisible();
  expect(requests.filter(path => path.startsWith('/i18n/'))).toEqual(['/i18n/en.json']);
  expect(sources.has('landing-showcase.ts')).toBe(false);
  expect(requests.some(path => path.includes('onboarding-arch'))).toBe(false);
  await page.locator('#showcase-heading').scrollIntoViewIfNeeded();
  await expect(page.getByRole('tab').first()).toBeVisible();
  expect(sources.has('landing-showcase.ts')).toBe(true);
  await page.locator('a[href="/auth/login"]:visible').first().click();
  await expect(page.locator('#login-email')).toBeVisible();
  for (const file of ['admin-shell.ts', 'lesson-block-editor.ts', 'ui-lesson-handbook.ts', 'word-menu-panel.ts',
    'ui-flashcard-deck.ts', 'ui-sentence-builder.ts', 'ui-word-match-game.ts', 'offline-storage.service.ts']) {
    expect(sources.has(file), file).toBe(false);
  }
});

test('vocabulary loads lists and the dialog on demand without fetching other workspaces', async ({ page }) => {
  const { requests, sources } = observe(page);
  await page.route('**/api/**', route => {
    const path = new URL(route.request().url()).pathname;
    const fixtures: Record<string, unknown> = {
      '/api/auth/refresh': { user, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z' },
      '/api/languages/options': learningOptions,
      '/api/me/words': { items: [], topics: [], summary: { totalWords: 0, masteredCount: 0, dueCount: 0, addedThisWeek: 0 } },
      '/api/lexemes': [],
    };
    return route.fulfill({ status: path in fixtures ? 200 : 404, json: fixtures[path] ?? {} });
  });
  await page.goto('/app/vocabulary');
  await expect(page.locator('ll-vocabulary-dictionary-tab')).toBeVisible();
  expect(requests).not.toContain('/api/lexemes');
  expect(requests).not.toContain('/api/me/reviews/due');
  expect(sources.has('vocabulary-lists-tab.ts')).toBe(false);
  expect(sources.has('vocabulary-add-word-modal.ts')).toBe(false);
  await page.getByRole('tab').last().click();
  await expect(page.locator('ll-vocabulary-lists-tab')).toBeVisible();
  await expect.poll(() => requests.filter(path => path === '/api/lexemes')).toHaveLength(1);
  expect(sources.has('vocabulary-lists-tab.ts')).toBe(true);
  await page.getByRole('button', { name: 'Додати слово', exact: true }).first().click();
  await expect(page.getByRole('dialog')).toBeVisible();
  expect(sources.has('vocabulary-add-word-modal.ts')).toBe(true);
  expect(sources.has('vocabulary-flashcards-tab.ts')).toBe(false);
  expect(sources.has('translation-management.ts')).toBe(false);
  expect(sources.has('word-menu-panel.ts')).toBe(false);
});

test('secondary panels stay outside the static dependencies of their host pages', () => {
  const panels: Record<string, string[]> = {
    'admin-course-editor-page': ['lesson-block-editor', 'ui-lesson-handbook', 'module-lesson-generator'],
    'admin-ai-page': ['translation-management'],
    'admin-content-ops-page': ['admin-taxonomy-tab'],
    'admin-ai-course-studio-page': ['module-lesson-generator'],
    'profile-page': ['profile-security-tab', 'profile-privacy-tab', 'profile-notifications-tab', 'profile-billing-tab'],
    'ai-translator-page': ['translator-history-list'],
    'language-landing-page': ['lesson-reader', 'ui-lesson-handbook'],
  };
  for (const [host, components] of Object.entries(panels)) {
    const entry = Object.keys(outputs).find(file => outputs[file].entryPoint?.endsWith('/' + host + '.ts'));
    expect(entry, host).toBeDefined();
    const files = new Set([entry!]);
    for (const file of files) {
      for (const dependency of outputs[file].imports) {
        if (!dependency.external && dependency.kind !== 'dynamic-import') files.add(dependency.path);
      }
    }
    const inputs = [...files].flatMap(file => Object.keys(outputs[file].inputs));
    for (const component of components) {
      const source = '/' + component + '.ts';
      expect(Object.values(outputs).some(chunk => chunk.entryPoint?.endsWith(source)), component).toBe(true);
      expect(inputs.some(path => path.endsWith(source)), host + ' eagerly loads ' + component).toBe(false);
    }
  }
});
