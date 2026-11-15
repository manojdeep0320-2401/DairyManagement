const CACHE_NAME = 'dairyflow-static-v1';
const OFFLINE_SHELL = '/offline-collections.html';
const STATIC_FILES = [
  OFFLINE_SHELL, '/manifest.webmanifest', '/pwa-icon.svg', '/css/site.css',
  '/js/milk-offline.js', '/js/milk-collection-entry.js', '/js/milk-queue.js',
  '/lib/bootstrap/dist/css/bootstrap.min.css', '/lib/bootstrap/dist/js/bootstrap.bundle.min.js'
];

self.addEventListener('install', event => {
  event.waitUntil(caches.open(CACHE_NAME).then(cache => cache.addAll(STATIC_FILES)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', event => {
  event.waitUntil(caches.keys().then(keys => Promise.all(keys.filter(key => key.startsWith('dairyflow-') && key !== CACHE_NAME).map(key => caches.delete(key))))
    .then(() => self.clients.claim()));
});

self.addEventListener('fetch', event => {
  const request = event.request;
  const url = new URL(request.url);
  if (request.method !== 'GET' || url.origin !== self.location.origin) return;

  if (request.mode === 'navigate') {
    event.respondWith(fetch(request).catch(async () => {
      const path = url.pathname.toLowerCase();
      if (path.startsWith('/milkcollections/')) return (await caches.match(OFFLINE_SHELL)) || Response.error();
      return new Response('You are offline. Reconnect to continue.', { status: 503, headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
    }));
    return;
  }

  if (STATIC_FILES.includes(url.pathname)) {
    event.respondWith(caches.match(request).then(cached => cached || fetch(request).then(response => {
      if (response.ok) caches.open(CACHE_NAME).then(cache => cache.put(request, response.clone()));
      return response;
    })));
  }
});
