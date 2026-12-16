import { expect, test, type Page } from '@playwright/test';

test.use({ serviceWorkers: 'block' });

const user = {
  id: 'student', roles: ['Student'], activeTargetLanguage: 'es', uiLocale: 'uk',
  displayName: 'Учень', onboardingCompleted: true, entitlements: { 'mobile.offline': true },
};

function course(id: string) {
  return {
    id, slug: id, title: `Spanish ${id}`, summary: 'A course', targetLanguage: 'es',
    levelScale: 'CEFR', levelCode: 'A1', instructionLocale: 'uk', moduleCount: 1, lessonCount: 1,
  };
}

function manifest(id: string) {
  const { slug, title, ...rest } = course(id);
  return {
    ...rest, courseId: id, courseSlug: slug, courseTitle: title, manifestVersion: 1,
    generatedAtUtc: new Date().toISOString(), checksumSha256: id,
    lessons: [{
      lessonId: 'l-' + id, slug: 'first', title: 'First lesson', moduleId: 'module-' + id,
      moduleTitle: 'Module', modulePosition: 1, lessonPosition: 1, revisionNumber: 1,
      summary: '', theoryText: '', examplesText: '', contentJson: null,
    }],
  };
}

async function setupCatalog(page: Page, empty = false) {
  const calls = { unexpected: [] as string[], dashboard: 0, profile: 0, refresh: 0, catalog: 0, manifests: [] as string[] };
  const items = Array.from({ length: 12 }, (_, i) => course('c' + (i + 1)));
  await page.route('**/api/**', route => {
    const path = new URL(route.request().url()).pathname;
    if (path === '/api/auth/refresh') {
      calls.refresh++;
      return route.fulfill({ json: { user, accessToken: 'test-' + calls.refresh, expiresAtUtc: '2099-01-01T00:00:00Z' } });
    }
    if (path === '/api/me/dashboard') {
      // Cap the regression so a loop cannot flood the test runner.
      if (++calls.dashboard > 6) return route.fulfill({ status: 503, json: {} });
      return route.fulfill({ json: { targetLanguage: 'es', rewards: {}, activeCourses: empty ? [] : [items[0]] } });
    }
    if (path === '/api/me/profile') {
      calls.profile++;
      return route.fulfill({ json: { activeLanguageProfile: { goals: [] } } });
    }
    if (path === '/api/me/rewards/summary') return route.fulfill({ json: { totalXp: 0 } });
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

async function seedDownloads(page: Page) {
  await page.goto('/i18n/uk.json');
  const packages = ['c1', 'c13'].map(id => ({
    storageKey: user.id + ':' + id, userId: user.id, courseId: id,
    downloadedAtUtc: new Date(0).toISOString(), manifest: manifest(id),
  }));
  await page.evaluate(rows => new Promise<void>((resolve, reject) => {
    const open = indexedDB.open('langlab_offline_v1', 2);
    open.onerror = () => reject(open.error);
    open.onupgradeneeded = () => {
      const db = open.result;
      db.createObjectStore('packages', { keyPath: 'storageKey' }).createIndex('byUser', 'userId');
      db.createObjectStore('pendingActions', { keyPath: 'clientEventId' }).createIndex('byUser', 'userId');
      db.createObjectStore('cabinetCache', { keyPath: 'key' });
    };
    open.onsuccess = () => {
      const db = open.result;
      const tx = db.transaction('packages', 'readwrite');
      for (const row of rows) tx.objectStore('packages').put(row);
      tx.oncomplete = () => { db.close(); resolve(); };
      tx.onabort = () => reject(tx.error);
    };
  }), packages);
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
