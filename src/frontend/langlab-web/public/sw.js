// The production build supplies only public files discovered in the Angular build.
const BUILD = null;

if (BUILD) {
  const prefix = 'langlab-shell-';
  const name = prefix + BUILD.version;
  const optional = { learning: BUILD.learning, ...BUILD.locales };
  const assets = new Set([...BUILD.shell, ...Object.values(optional).flat()]);
  const marker = group => '/.langlab/offline/' + group;
  const pending = new Map();
  const images = new Set(BUILD.images);

  function cacheable(response) {
    return response.ok && response.type === 'basic' && !response.redirected &&
      !/private|no-store/i.test(response.headers.get('cache-control') ?? '');
  }

  async function store(cache, path, fresh) {
    if (!fresh && await cache.match(path)) return;
    const response = await fetch(path, { credentials: 'omit', cache: fresh ? 'no-store' : 'default' });
    const type = response.headers.get('content-type') ?? '';
    if (!cacheable(response) || (path.endsWith('.js') && !type.includes('javascript')) ||
        (path.endsWith('.css') && !type.includes('text/css')) ||
        (path.endsWith('.json') && (!type.includes('json') || !(await response.clone().json()).common?.retry)) ||
        (path === '/index.html' && !(await response.clone().text()).includes(BUILD.main))) {
      throw new Error('Missing offline asset: ' + path);
    }
    await cache.put(path, response);
  }

  async function prepare(cache, group, fresh = false) {
    if (await cache.match(marker(group))) return;
    await Promise.all(optional[group].map(path => store(cache, path, fresh)));
    await cache.put(marker(group), new Response('ready'));
  }

  async function install() {
    const cache = await caches.open(name);
    try {
      await Promise.all(BUILD.shell.map(path => store(cache, path, true)));
      // Carry previously selected dictionaries and downloaded courses into the next version.
      for (const key of await caches.keys()) {
        if (key === name || !key.startsWith(prefix)) continue;
        const previous = await caches.open(key);
        for (const group of Object.keys(optional)) {
          if (await previous.match(marker(group))) await prepare(cache, group, true);
        }
      }
    } catch (error) {
      await caches.delete(name);
      throw error;
    }
  }

  self.addEventListener('message', event => {
    const { type, group } = event.data ?? {};
    if (type !== 'cache-assets' || typeof group !== 'string' || !Object.hasOwn(optional, group)) return;
    if (!pending.has(group)) {
      pending.set(group, caches.open(name).then(cache => prepare(cache, group)).finally(() => pending.delete(group)));
    }
    event.waitUntil(pending.get(group));
  });

  // Keep the previous worker and its hashed bundles until all of its tabs have closed.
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
    const dictionary = !url.search && path.startsWith('/i18n/') && assets.has(path);
    if (appNavigation || dictionary) {
      // Prefer live content, but only install() may replace the versioned shell.
      // An online navigation can already point at bundles from the next deployment.
      const cacheKey = appNavigation ? '/index.html' : path;
      event.respondWith((async () => {
        const cache = await caches.open(name);
        let response;
        try {
          response = await fetch(request, { cache: 'no-cache' });
        } catch {
          return (await cache.match(cacheKey)) ?? Response.error();
        }
        if (!response.ok) return (await cache.match(cacheKey)) ?? response;
        if (dictionary && cacheable(response) && response.headers.get('content-type')?.includes('json')) {
          await cache.put(cacheKey, response.clone()).catch(() => undefined);
        }
        return response;
      })());
      return;
    }
    if (!url.search && assets.has(path)) {
      event.respondWith(caches.open(name).then(async cache =>
        (await cache.match(path)) ?? fetch(request)));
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
