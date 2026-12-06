const SHELL_CACHE = 'langlab-shell-v3';
const SHELL_ASSETS = [
  '/',
  '/index.html',
  '/manifest.webmanifest',
  '/favicon.ico',
  '/i18n/uk.json',
  '/i18n/en.json',
  '/images/course-cover-spain.jpg',
  '/images/course-cover-spain-night.jpg',
  '/images/onboarding-arch.jpg',
  '/images/onboarding-arch-night.jpg',
  '/images/hero-spain.jpg',
  '/images/hero-spain-night.jpg',
  '/images/auth-tower.jpg',
  '/images/auth-tower-night.jpg',
];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(SHELL_CACHE).then((cache) =>
      Promise.allSettled(SHELL_ASSETS.map((url) => cache.add(url))),
    ),
  );
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((k) => k !== SHELL_CACHE).map((k) => caches.delete(k))),
    ),
  );
  self.clients.claim();
});

self.addEventListener('fetch', (event) => {
  const req = event.request;
  if (req.method !== 'GET') return;

  const url = new URL(req.url);

  // Never cache authenticated API or SignalR hub traffic in CacheStorage;
  // private offline data lives exclusively in user-scoped IndexedDB (wiped on logout/downgrade).
  if (url.pathname.startsWith('/api/') || url.pathname.startsWith('/hubs/')) {
    return;
  }

  // Only handle same-origin app shell, lazy chunks, i18n JSON, and local images
  if (url.origin !== self.location.origin) {
    return;
  }

  event.respondWith(
    fetch(req)
      .then((res) => {
        if (res.ok && res.type === 'basic') {
          const clone = res.clone();
          caches.open(SHELL_CACHE).then((cache) => cache.put(req, clone)).catch(() => undefined);
        }
        return res;
      })
      .catch(async () => {
        const cached = await caches.match(req, { ignoreSearch: req.mode === 'navigate' });
        if (cached) return cached;

        if (req.mode === 'navigate') {
          const indexFallback =
            (await caches.match('/index.html')) || (await caches.match('/'));
          if (indexFallback) return indexFallback;
        }

        return new Response('Offline', { status: 503, statusText: 'Offline' });
      }),
  );
});
