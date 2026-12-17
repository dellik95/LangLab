import { expect, test } from '@playwright/test';
import { createServer } from 'node:http';
import { readFileSync, readdirSync } from 'node:fs';
import { extname, join, resolve } from 'node:path';
import { course, user } from './mocked/catalog-fixture';
import { learningOptions } from './mocked/learning-options';

const dist = resolve('../../src/frontend/langlab-web/dist/langlab-web');
const root = join(dist, 'browser');
const { outputs } = JSON.parse(readFileSync(join(dist, 'browser-stats.json'), 'utf8'));
const assets = new Set(readdirSync(root, { recursive: true, encoding: 'utf8' }).map(name => '/' + name.replaceAll('\\', '/')));
const mime: Record<string, string> = {
  '.html': 'text/html', '.css': 'text/css', '.js': 'text/javascript', '.json': 'application/json',
  '.webp': 'image/webp', '.svg': 'image/svg+xml', '.png': 'image/png', '.woff2': 'font/woff2',
};
const examples = ['Hola', 'Adiós', 'Gracias'].map(target => ({ target, translation: target + '!' }));
const lesson = { id: 'demo', lessonId: 'demo', title: 'Lesson', targetLanguage: 'es',
  contentJson: JSON.stringify({ sections: [{ title: 'Section', blocks: [{ title: 'Words', examples }] }] }) };

// Browser request interception disables the HTTP cache. Serve fixtures and static files on one origin.
const server = createServer((request, response) => {
  const path = new URL(request.url!, 'http://localhost').pathname;
  if (path.startsWith('/api/')) {
    const data: Record<string, unknown> = {
      '/api/languages/options': learningOptions,
      '/api/courses': { items: [course('one')], page: 1, totalPages: 1, pageSize: 12, totalCount: 1 },
      '/api/me/profile': { activeLanguageProfile: { goals: [] } },
      '/api/lessons/demo': lesson,
    };
    if (request.headers.referer?.includes('/app/')) {
      data['/api/auth/refresh'] = { user, accessToken: 'fixture', expiresAtUtc: '2099-01-01T00:00:00Z' };
    }
    response.writeHead(path in data ? 200 : path.endsWith('/refresh') ? 401 : 404,
      { 'Content-Type': 'application/json', 'Cache-Control': 'no-store' });
    response.end(JSON.stringify(data[path] ?? {}));
    return;
  }
  const file = extname(path) ? path : '/index.html';
  if (!assets.has(file)) { response.writeHead(404).end(); return; }
  response.writeHead(200, {
    'Content-Type': mime[extname(file)] ?? 'application/octet-stream',
    'Cache-Control': file === '/index.html' ? 'no-store' : 'max-age=3600',
  });
  response.end(readFileSync(join(root, file)));
});
let origin: string;
test.beforeAll(async () => {
  await new Promise<void>(done => server.listen(0, '127.0.0.1', done));
  const address = server.address();
  if (!address || typeof address === 'string') throw new Error('Missing local server');
  origin = 'http://127.0.0.1:' + address.port;
});
test.afterAll(() => { server.close(); });

const routes = {
  '/': 'll-landing-page ll-link a',
  '/courses': 'll-course-card a',
  '/auth/login': '#login-email',
  '/app/courses': 'll-course-card a',
  '/app/lessons/demo': 'll-word-match-game button',
};
for (const [path, selector] of Object.entries(routes)) {
  test('startup ' + path, async ({ browser }) => {
    const visits: Record<string, number[]> = {};
    for (let run = 0; run < 5; run++) {
      const page = await browser.newPage({ serviceWorkers: 'block', viewport: { width: 1366, height: 768 } });
      try {
        for (const visit of ['cold', 'repeat']) {
          await page.goto(origin + path, { waitUntil: 'domcontentloaded' });
          await page.waitForFunction(sel => {
            const element = document.querySelector<HTMLElement>(sel);
            return element && element.getBoundingClientRect().width && !element.matches(':disabled');
          }, selector, { polling: 'raf', timeout: 5000 });
          const ready = await page.evaluate(() => performance.now());
          await page.waitForLoadState('networkidle');
          const resources = await page.evaluate(() => (performance.getEntriesByType('resource') as PerformanceResourceTiming[])
            .map(r => ({ name: new URL(r.name).pathname.slice(1), bytes: r.decodedBodySize, sent: r.transferSize })));
          const scripts = resources.filter(r => r.name.endsWith('.js'));
          const dictionaries = resources.filter(r => r.name.includes('i18n/') && r.name.endsWith('.json'));
          const images = resources.filter(r => r.name.startsWith('images/'));
          if (path === '/') expect(images.some(image => image.name.includes('onboarding-arch'))).toBe(false);
          const sum = (rows: typeof resources) => rows.reduce((n, r) => n + r.bytes, 0);
          const modules = scripts.flatMap(r => Object.keys(outputs[r.name]?.inputs ?? {}));
          const learning = modules.filter(name => /ui-(lesson-handbook|word-match-game|sentence-builder|flashcard-deck)\.ts$/.test(name));
          expect(dictionaries.map(item => item.name)).toEqual(['i18n/uk.json']);
          expect(modules.some(name => /lesson-block-editor|word-menu-panel|admin-shell|translation-management/.test(name))).toBe(false);
          if (path === '/app/lessons/demo') expect(learning.length).toBeGreaterThan(0);
          else expect(learning).toEqual([]);
          const metrics = { js: sum(scripts), dictionary: sum(dictionaries), jsonCount: dictionaries.length,
            images: sum(images), imageCount: images.length, transferred: resources.reduce((n,r) => n + r.sent, 0),
            readyMs: Math.round(ready), learning: learning.length };
          for (const [key, value] of Object.entries(metrics)) (visits[visit + '.' + key] ??= []).push(value);
          await page.goto('about:blank');
        }
      } finally { await page.close(); }
    }
    const median = Object.fromEntries(Object.entries(visits).map(([key, values]) => [key, values.sort((a,b) => a-b)[2]]));
    console.log('PERF', path, JSON.stringify(median));
    expect(median['cold.js']).toBeGreaterThan(0);
  });
}
