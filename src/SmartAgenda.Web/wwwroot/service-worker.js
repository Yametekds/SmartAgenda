// Service worker mínimo para que la app se pueda instalar como PWA. No guarda nada en caché:
// la app necesita siempre el servidor.
self.addEventListener('install', () => {
    self.skipWaiting();
});

self.addEventListener('activate', (event) => {
    event.waitUntil(self.clients.claim());
});

self.addEventListener('fetch', (event) => {
    event.respondWith(fetch(event.request));
});
