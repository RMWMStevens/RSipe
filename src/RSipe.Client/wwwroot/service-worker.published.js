// The service worker of the published app, after the Blazor PWA template. It caches the app for
// offline use and fast starts. How it differs from the template:
// 1. A new version waits until the app sends SKIP_WAITING, after a tap on the update banner.
// 2. Asset URLs resolve against the site root, because the asset list names them app/_framework/...
// 3. Only requests under /app/ go through the cache, and the CJK culture data is never fetched.

self.importScripts('./service-worker-assets.js');
self.addEventListener('install', event => event.waitUntil(onInstall()));
self.addEventListener('activate', event => event.waitUntil(onActivate()));
self.addEventListener('fetch', onFetch);
self.addEventListener('message', event => {
    if (event.data?.type === 'SKIP_WAITING') {
        self.skipWaiting();
    }
});

const cacheNamePrefix = 'offline-cache-';
const cacheName = `${cacheNamePrefix}${self.assetsManifest.version}`;
const offlineAssetsInclude = [/\.dll$/, /\.pdb$/, /\.wasm/, /\.html/, /\.js$/, /\.json$/, /\.css$/, /\.woff$/, /\.png$/, /\.jpe?g$/, /\.gif$/, /\.ico$/, /\.blat$/, /\.dat$/, /\.webmanifest$/];
// The worker itself never goes in its own cache. Chinese, Japanese and Korean culture data is
// only for browsers in those languages, which the app does not support.
const offlineAssetsExclude = [/(^|\/)service-worker\.js$/, /icudt_CJK/];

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

async function onActivate() {
    // Delete the caches of older versions.
    const cacheKeys = await caches.keys();
    await Promise.all(cacheKeys
        .filter(key => key.startsWith(cacheNamePrefix) && key !== cacheName)
        .map(key => caches.delete(key)));
}

function onFetch(event) {
    const request = event.request;
    // Anything outside the app, such as /api, goes to the network without the worker.
    if (request.method !== 'GET' || !request.url.startsWith(scopeUrl)) {
        return;
    }

    event.respondWith(fromCacheOrNetwork(request));
}

async function fromCacheOrNetwork(request) {
    // A navigation inside the app gets the cached index.html, so deep links work offline.
    const isAppNavigation = request.mode === 'navigate' && !manifestUrlList.includes(request.url);
    const cache = await caches.open(cacheName);
    const cachedResponse = await cache.match(isAppNavigation ? indexUrl : request);
    return cachedResponse || fetch(request);
}
