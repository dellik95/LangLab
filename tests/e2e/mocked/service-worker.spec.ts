import { chromium, expect, test, type Page } from '@playwright/test';
import { createServer } from 'node:http';
import { mkdtempSync, readFileSync, readdirSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { seedDownloads, user } from './catalog-fixture';
import { learningOptions } from './learning-options';

async function update(page: Page) {
  return page.evaluate(async () => {
    const registration = await navigator.serviceWorker.ready;
    await registration.update();
    const worker = registration.installing ?? registration.waiting;
    if (!worker) return 'redundant';
    if (worker.state !== 'installing') return worker.state;
    return new Promise<string>(resolve => worker.addEventListener('statechange', () => resolve(worker.state), { once: true }));
  });
}

// Serve two different build hashes at the same origin. The worker's own fetches bypass page.route().
test('a failed update and two tabs preserve the previous shell and a cold offline course', async () => {
  test.setTimeout(60_000);
  const dist = resolve('../../src/frontend/langlab-web/dist/langlab-web/browser');
  const files = new Set(readdirSync(dist));
  const main = [...files].find(file => /^main-.*\.js$/.test(file))!;
  let version = 'initial';
  const images = new Set<string>();
  const server = createServer((request, response) => {
    const path = new URL(request.url!, 'http://localhost').pathname;
    const json = (body: unknown) => {
      response.setHeader('content-type', 'application/json');
      response.end(JSON.stringify(body));
    };
    if (path === '/api/auth/refresh') return json({ user, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z' });
    if (path === '/api/languages/options') return json(learningOptions);
    if (path === '/api/me/dashboard') return json({ targetLanguage: 'es', rewards: { targetLanguage: 'es' }, activeCourses: [] });
    if (path === '/api/me/profile') return json({ activeLanguageProfile: { goals: [] } });
    if (path === '/api/courses') return json({ items: [], totalPages: 1 });
    if (path === '/i18n/uk.json' || path === '/i18n/en.json') {
      return json(JSON.parse(readFileSync(join(dist, path), 'utf8')));
    }
    if (path.startsWith('/api/') || path.startsWith('/hubs/') || path === '/unknown') return json({});
    if (path.startsWith('/images/')) {
      images.add(path);
      if (path === '/images/onboarding-arch.jpg' || path === '/images/course-cover-spain.jpg') {
        response.setHeader('content-type', 'image/jpeg');
        return response.end(readFileSync(join(dist, path)));
      }
    }
    const entry = version === 'initial' ? main : 'main-' + version + '.js';
    const file = path.startsWith('/app/') ? 'index.html' : path.slice(1) === entry ? main : path.slice(1);
    if (!files.has(file) || (version === 'broken' && file === main) || !/\.(js|css|html|ico|webmanifest)$/.test(file)) {
      response.writeHead(404).end();
      return;
    }
    const type = file.endsWith('.html') ? 'text/html' : file.endsWith('.js') ? 'application/javascript'
      : file.endsWith('.css') ? 'text/css' : 'application/octet-stream';
    response.setHeader('content-type', type);
    response.setHeader('cache-control', 'no-cache');
    const data = readFileSync(join(dist, file));
    if (file.endsWith('.ico')) return response.end(data);
    let source = data.toString('utf8').replaceAll(main, entry);
    if (file === 'sw.js') source = source.replace(/"version":"[^"]+"/, '"version":"' + version + '"');
    response.end(source);
  });
  await new Promise<void>(resolve => server.listen(0, '127.0.0.1', resolve));
  const address = server.address();
  if (!address || typeof address === 'string') throw new Error('Missing local server address');
  const baseURL = 'http://127.0.0.1:' + address.port;
  // A short profile path keeps Chromium CacheStorage filenames within Windows path limits.
  const profile = mkdtempSync(join(tmpdir(), 'll-'));
  const launch = () => chromium.launchPersistentContext(profile, {
    baseURL, serviceWorkers: 'allow', headless: true,
  });
  let context = await launch();
  try {
    const page = context.pages()[0];
    await seedDownloads(page, JSON.stringify({
      sections: [], practice: { words: [], translations: [], gaps: [{ prompt: 'Offline question', solution: 'Hola' }] },
    }));
    await page.evaluate(() => caches.open('other-application').then(() => undefined));
    await page.goto('/app/courses');
    await page.evaluate(async () => { await navigator.serviceWorker.ready; });
    await page.waitForFunction(() => !!navigator.serviceWorker.controller);
    const second = await context.newPage();
    await second.goto('/app/courses');
    await second.waitForSelector('ll-catalog-page');
    expect(images.size).toBeLessThan(8);
    await page.evaluate(() => Promise.all(['/api/private', '/hubs/test', '/unknown', '/images/private.jpg?token=test']
      .map(path => fetch(path).then(response => response.status))));
    await page.waitForFunction(async () => {
      const cache = await caches.open('langlab-shell-initial');
      return !!await cache.match('/.langlab/offline/learning') && !!await cache.match('/.langlab/offline/uk');
    });
    const cached = await page.evaluate(async () => {
      const cache = await caches.open('langlab-shell-initial');
      return (await cache.keys()).map(request => request.url);
    });
    expect(cached.some(path => path.endsWith('/' + main))).toBe(true);
    expect(cached.some(path => path.endsWith('/i18n/uk.json'))).toBe(true);
    expect(cached.some(path => path.endsWith('/i18n/en.json'))).toBe(false);
    expect(cached.some(path => /\/api\/|\/hubs\/|\/unknown|\?/.test(path))).toBe(false);
    version = 'broken';
    expect(await update(page)).toBe('redundant');
    expect(await page.evaluate(() => caches.keys())).not.toContain('langlab-shell-broken');
    version = 'next';
    expect(await update(page)).toBe('installed');
    await context.setOffline(true);
    for (const tab of [page, second]) {
      await tab.goto('/app/courses/c13');
      await expect(tab.getByText(/First lesson/).first()).toBeVisible();
    }
    await page.close();
    await second.close();
    await context.close();
    context = await launch();
    await context.setOffline(true);
    const cold = context.pages()[0] ?? await context.newPage();
    await cold.goto('/app/courses/c13');
    await expect(cold.getByText(/First lesson/).first()).toBeVisible();
    await expect.poll(() => cold.evaluate(() => caches.keys())).toContain('langlab-shell-next');
    const names = await cold.evaluate(() => caches.keys());
    expect(names).toContain('other-application');
    expect(names).not.toContain('langlab-shell-initial');
    await cold.goto('/app/lessons/l-c13');
    const answer = cold.getByRole('textbox', { name: 'Offline question' });
    await answer.fill('Hola');
    await cold.getByRole('button', { name: 'Перевірити', exact: true }).click();
    await expect(cold.getByText('Прогрес у черзі синхронізації')).toBeVisible();
    await cold.reload();
    await expect(answer).toHaveValue('Hola');
    await expect(cold.getByText('Прогрес у черзі синхронізації')).toBeVisible();
    await context.setOffline(false);
    await cold.goto('/app/courses');
    await expect(cold.locator('ll-catalog-page')).toBeVisible();
  } finally {
    await context.close();
    server.closeAllConnections();
    server.close();
    rmSync(profile, { recursive: true, force: true, maxRetries: 3 });
  }
});
