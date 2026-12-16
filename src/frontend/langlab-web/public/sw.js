// The production build supplies only public files discovered in the Angular build.
const BUILD = null;

if (BUILD) {
  const prefix = 'langlab-shell-';
  const name = prefix + BUILD.version;
  const required = new Set([...BUILD.shell, ...BUILD.learning]);
  const images = new Set(BUILD.images);

  function cacheable(response) {
    return response.ok && response.type === 'basic' && !response.redirected &&
      !/private|no-store/i.test(response.headers.get('cache-control') ?? '');
  }

  async function install() {
    const cache = await caches.open(name);
    try {
      await Promise.all([...required].map(async path => {
        const response = await fetch(path, { credentials: 'omit', cache: 'no-store' });
        const type = response.headers.get('content-type') ?? '';
        if (!cacheable(response) || (path.endsWith('.js') && !type.includes('javascript')) ||
            (path.endsWith('.css') && !type.includes('text/css')) ||
            (path === '/index.html' && !(await response.clone().text()).includes(BUILD.main))) {
          throw new Error('Missing offline asset: ' + path);
        }
        await cache.put(path, response);
      }));
    } catch (error) {
      await caches.delete(name);
      throw error;
    }
  }

  // Let the browser wait for existing tabs to close before retiring their hashed assets.
  self.addEventListener('install', event => event.waitUntil(install()));
  self.addEventListener('activate', event => event.waitUntil((async () => {
    const keys = await caches.keys();
    await Promise.all(keys.filter(key => key.startsWith(prefix) && key !== name).map(key => caches.delete(key)));
    await self.clients.claim();
  })()));

  self.addEventListener('fetch', event => {
    const request = event.request;
    const url = new URL(request.url);
    if (request.method !== 'GET' || url.origin !== self.location.origin ||
        request.headers.has('authorization') || request.headers.has('range')) return;

    const path = url.pathname;
    const appNavigation = request.mode === 'navigate' &&
      (path === '/' || path === '/app' || path.startsWith('/app/') || path === '/courses' || path.startsWith('/courses/'));
    if (appNavigation || (!url.search && required.has(path))) {
      // Navigation never writes personalized URLs to shared storage.
      event.respondWith(caches.open(name).then(async cache =>
        (await cache.match(appNavigation ? '/index.html' : path)) ?? fetch(request)));
      return;
    }
    if (url.search || !images.has(path)) return;
    const cached = caches.open(name).then(cache => cache.match(path));
    const reply = cached.then(hit => hit ?? fetch(path, { credentials: 'omit' }));
    // Clone before returning the body to the page and keep the write alive.
    const save = reply.then(response => {
      if (!cacheable(response) || !response.headers.get('content-type')?.startsWith('image/')) return;
      const copy = response.clone();
      return cached.then(async hit => {
        if (!hit) await (await caches.open(name)).put(path, copy);
      });
    });
    event.waitUntil(save.catch(() => undefined));
    event.respondWith(reply);
  });
}
