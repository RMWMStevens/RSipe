// The service worker of the published app, after the Blazor PWA template. It caches the app for
// offline use and fast starts. How it differs from the template:
// 1. A new version waits until the app sends SKIP_WAITING (a tap on the update banner) or APPLY_IF_ALONE (js/update.js).
// 2. Asset URLs resolve against the site root, because the asset list names them app/_framework/...
// 3. Only requests under /app/ go through the cache, and the photos of recipes (below).
// 4. It shows the freezer reminders that the server pushes, and a tap on one opens the week page.
//
// A photo of a recipe that the app kept for offline use (js/copies.js, cache `rsipe-photos`) is answered from there, else from
// the network. A photo's path holds its random name, which changes with the photo, so a kept answer is never stale.

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', onFetch);
self.addEventListener('message', onMessage);
self.addEventListener('push', onPush);
self.addEventListener('notificationclick', onNotificationClick);

const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
// The worker itself never goes in its own cache.
const offlineAssetsExclude = [/(^|\/)service-worker\.js$/];

const photoCacheName = 'rsipe-photos';
// /api/v1/recipes/{id}/photos/{name} and .../{name}/small
const photoPath = /^\/api\/v1\/recipes\/\d+\/photos\/[\w-]+(\/small)?$/;

const siteRoot = new URL('/', self.origin);
const scopeUrl = new URL('/app/', self.origin).href;
const indexUrl = new URL('/app/index.html', self.origin).href;
const manifestUrlList = self.assetsManifest.assets.map(asset => new URL(asset.url, siteRoot).href);

async function onInstall() {
    // Fetch and cache all matching items from the assets manifest.
    const assetsRequests = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => new Request(new URL(asset.url, siteRoot).href, { integrity: asset.hash, cache: 'no-cache' }));
    const cache = await caches.open(cacheName);
    await cache.addAll(assetsRequests);
}

// SKIP_WAITING: the user tapped the update banner, so the new version takes over. APPLY_IF_ALONE: the
// page applies it by itself (js/update.js). Taking over deletes the old cache, which the lazy scripts of
// another open window would need, so with more than one window of the app open (the windows in this
// worker's scope, not the install page or a share page) the worker stays waiting and tells the page.
function onMessage(event) {
    if (event.data?.type === 'SKIP_WAITING') {
        self.skipWaiting();
    } else if (event.data?.type === 'APPLY_IF_ALONE') {
        event.waitUntil(applyIfAlone(event.source));
    }
}

async function applyIfAlone(page) {
    const everyWindow = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    const windows = everyWindow.filter(client => client.url.startsWith(scopeUrl));
    if (windows.length <= 1) {
        self.skipWaiting();
    } else {
        page?.postMessage({ type: 'NOT_APPLIED' });
    }
}

// A freezer reminder: the server sends { title, body }. A browser demands a notification for every push. One
// tag, so a new reminder takes the place of one that was not opened, and it still sounds (renotify).
function onPush(event) {
    let message = {};
    try {
        message = event.data?.json() ?? {};
    } catch (error) {
        console.warn('RSipe could not read a push.', error);
    }
    event.waitUntil(self.registration.showNotification(message.title || 'RSipe', {
        body: message.body || '',
        icon: '/app/icons/rsipe-logo-192.png',
        tag: 'rsipe-reminder',
        renotify: true,
    }));
}

// A tap on a reminder opens the week page. A window that shows it already comes forward; any other window of the
// app keeps its page, so nothing typed there is lost.
function onNotificationClick(event) {
    event.notification.close();
    event.waitUntil(openWeekPage());
}

async function openWeekPage() {
    const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    const open = windows.find(client => new URL(client.url).pathname === '/app/week');
    return open ? open.focus() : self.clients.openWindow('/app/week');
}

async function onActivate() {
    // Delete the caches of older versions.
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
}

function onFetch(event) {
    const request = event.request;
    if (request.method !== 'GET') {
        return;
    }

    const url = new URL(request.url);
    if (url.origin === self.origin && photoPath.test(url.pathname)) {
        event.respondWith(photoFromCacheOrNetwork(request));
        return;
    }

    // Anything else outside the app, such as /api, goes to the network without the worker.
    if (!request.url.startsWith(scopeUrl)) {
        return;
    }

    event.respondWith(fromCacheOrNetwork(request));
}

async function photoFromCacheOrNetwork(request) {
    // `ignoreVary`: an <img> sends other Accept headers than the fetch() that kept the photo. `caches.match` with a
    // `cacheName` makes no empty cache when none was kept, and a failed lookup falls back to the network.
    const cachedResponse = await caches.match(request.url, { cacheName: photoCacheName, ignoreVary: true }).catch(() => undefined);
    return cachedResponse || fetch(request);
}

async function fromCacheOrNetwork(request) {
    // A navigation inside the app gets the cached index.html, so deep links work offline.
    const isAppNavigation = request.mode === 'navigate' && !manifestUrlList.includes(request.url);
    const cache = await caches.open(cacheName);
    const cachedResponse = await cache.match(isAppNavigation ? indexUrl : request);
    return cachedResponse || fetch(request);
}
