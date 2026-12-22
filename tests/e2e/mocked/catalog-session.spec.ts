import { course, manifest, seedDownloads, user } from './catalog-fixture';
import { learningOptions } from '../mocked/learning-options';
import { expect, test, type Page } from '@playwright/test';

test.use({ serviceWorkers: 'block' });

async function setupCatalog(page: Page, empty = false) {
  const calls = { unexpected: [] as string[], dashboard: 0, profile: 0, refresh: 0, catalog: 0, manifests: [] as string[] };
  const items = Array.from({ length: 12 }, (_, i) => course('c' + (i + 1)));
  await page.route('**/api/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/languages/options') return route.fulfill({ json: learningOptions });
    if (path === '/api/auth/refresh') {
      calls.refresh++;
      return route.fulfill({ json: { user, accessToken: 'test-' + calls.refresh, expiresAtUtc: '2099-01-01T00:00:00Z' } });
    }
    if (path === '/api/me/dashboard') {
      // Cap the regression so a loop cannot flood the test runner.
      if (++calls.dashboard > 6) return route.fulfill({ status: 503, json: {} });
      return route.fulfill({ json: { targetLanguage: 'es', rewards: { targetLanguage: 'es' }, activeCourses: empty ? [] : [items[0]] } });
    }
    if (path === '/api/me/profile') {
      calls.profile++;
      return route.fulfill({ json: { activeLanguageProfile: { goals: [] } } });
    }
    if (path === '/api/me/rewards/summary') return route.fulfill({ json: { targetLanguage: 'es', totalXp: 0 } });
    if (path === '/api/courses') {
      calls.catalog++;
      return route.fulfill({ json: { items, page: 1, pageSize: items.length, totalCount: 13, totalPages: 2 } });
    }
    if (path.endsWith('/manifest')) {
      const id = path.split('/').at(-2)!;
      calls.manifests.push(id);
      if (id === 'c2') return route.fulfill({ status: 503, json: {} });
      return route.fulfill({ json: manifest(id) });
    }
    calls.unexpected.push(path);
    return route.fulfill({ status: 404, json: {} });
  });
  return calls;
}

for (const filter of ['', '?language=es']) {
  test('partial catalog preserves courses on later pages offline ' + (filter || 'without filters'), async ({ page }) => {
    const calls = await setupCatalog(page);
    await seedDownloads(page);
    await page.goto('/app/courses' + filter);
    await expect.poll(() => calls.manifests).toContain('c12');
    expect(calls).toMatchObject({ unexpected: [], dashboard: 1, profile: 1, catalog: 1 });
    // No HTTP fixture may satisfy a request once the learner goes offline.
    await page.unrouteAll({ behavior: 'wait' });
    await page.context().setOffline(true);
    await expect(page.getByText('Spanish c13', { exact: true }).first()).toBeVisible();
    await expect(page.getByText('Spanish c1', { exact: true }).first()).toBeVisible();
    await page.getByText('Spanish c13', { exact: true }).first().click();
    await expect(page).toHaveURL(/\/app\/courses\/c13/);
    await expect(page.getByText(/First lesson/).first()).toBeVisible();
  });
}

test('an empty dashboard is loaded once per catalog session', async ({ page }) => {
  const calls = await setupCatalog(page, true);
  await page.goto('/app/courses');
  await expect.poll(() => calls.manifests).toContain('c12');
  await expect(page.getByText('Spanish c1', { exact: true }).first()).toBeVisible();
  expect(calls).toMatchObject({ unexpected: [], dashboard: 1, profile: 1, catalog: 1 });
});

test('a 503 on the replay after refresh stays in the catalog and shows retry', async ({ page }) => {
  const calls = await setupCatalog(page);
  await page.route('**/api/courses*', route => {
    const status = ++calls.catalog === 1 ? 401 : 503;
    return route.fulfill({ status, json: {} });
  });
  await page.goto('/app/courses');
  await expect.poll(() => calls.catalog).toBe(2);
  await expect(page.locator('ll-catalog-page ll-state-box[kind="error"] button')).toBeVisible();
  await expect(page).toHaveURL(/\/app\/courses$/);
  expect(calls.unexpected).toEqual([]);
  expect(calls.refresh).toBe(2); // initial restore plus one refresh
});

test('catalog applies five deep-link values, server options, history and debounced search', async ({ page }) => {
  const calls = await setupCatalog(page);
  const queries: Record<string, unknown>[] = [];
  await page.route('**/api/courses', route => {
    const query = route.request().postDataJSON();
    queries.push(query);
    return route.fulfill({ json: { items: [course('travel')], page: query.page, totalPages: 4, totalCount: 48 } });
  });
  await page.goto('/app/courses?q=hola&level=b1&language=DE&program=Travel&page=2');
  const catalog = page.locator('ll-catalog-page');
  const search = catalog.locator('input[type=search]');
  await expect(search).toHaveValue('hola');
  await expect(catalog.locator('ll-target-language-selector select')).toHaveValue('de');
  await expect(catalog.getByRole('button', { name: 'Travel', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await expect(catalog.getByRole('button', { name: 'B1', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await expect(catalog.getByRole('button', { name: 'A2', exact: true })).toHaveCount(0);
  expect(queries).toHaveLength(1);
  expect(queries[0]).toMatchObject({ search: 'hola', levelCode: 'B1', targetLanguage: 'de', program: 'Travel', page: 2 });
  await catalog.getByRole('button', { name: 'Work', exact: true }).click();
  await expect.poll(() => queries.at(-1)).toMatchObject({ program: 'Work', page: 1 });
  await page.goBack();
  await expect.poll(() => queries.at(-1)).toMatchObject({ program: 'Travel', page: 2 });
  await search.fill('new');
  await search.fill('newest');
  await expect.poll(() => queries.at(-1)).toMatchObject({ search: 'newest', page: 1 });
  expect(queries.filter(query => query['search'] === 'new')).toHaveLength(0);
  expect(calls.unexpected).toEqual([]);
});

test('locale persists after reload and the next authenticated read sends the same language', async ({ page }) => {
  await setupCatalog(page);
  let locale = 'uk';
  const headers: string[] = [];
  await page.route('**/api/auth/refresh', route => route.fulfill({
    json: { user: { ...user, uiLocale: locale }, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z' },
  }));
  await page.route('**/api/me/locale', route => {
    locale = route.request().postDataJSON().uiLocale;
    return route.fulfill({ json: { uiLocale: locale, profileVersion: 2 } });
  });
  page.on('request', request => {
    if (new URL(request.url()).pathname === '/api/courses') headers.push(request.headers()['accept-language']);
  });
  await page.goto('/app/courses');
  await expect.poll(() => headers.at(-1)).toBe('uk');
  await page.locator('ll-locale-switcher:visible').getByRole('button', { name: 'EN' }).first().click();
  await expect.poll(() => locale).toBe('en');
  await page.reload();
  await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  await expect(page.getByText('Spanish c1', { exact: true }).first()).toBeVisible();
  expect(headers.at(-1)).toBe('en');
});
