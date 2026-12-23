// The service worker of the published app, after the Blazor PWA template. It caches the app for
// offline use and fast starts. How it differs from the template:
// 1. A new version waits until the app sends SKIP_WAITING (a tap on the update banner) or APPLY_IF_ALONE (js/update.js).
// 2. Asset URLs resolve against the site root, because the asset list names them app/_framework/...
// 3. Only requests under /app/ go through the cache, and the photos of recipes (below).
// 4. It shows the notices that the server pushes: freezer reminders, group invitations, photo imports and join requests.
//    A tap on a reminder opens the week page, on an invitation the Groups page, on the others the page they name; an
//    invitation's Accept and Decline buttons answer it.
// 5. A new version copies the unchanged files from the old cache and downloads only the rest.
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

// Caches every matching item of the assets manifest: a file an older cache holds with the same content is copied from
// there, the rest is downloaded. The copies are written after the download: addAll keeps nothing when one file fails, and
// then nothing is copied either.
async function onInstall() {
    const assets = self.assetsManifest.assets
        .filter(asset => offlineAssetsInclude.some(pattern => pattern.test(asset.url)))
        .filter(asset => !offlineAssetsExclude.some(pattern => pattern.test(asset.url)))
        .map(asset => ({ url: new URL(asset.url, siteRoot).href, hash: asset.hash }));
    const oldCaches = (await caches.keys()).filter(key => key.startsWith(cacheNamePrefix));
    const copies = await Promise.all(assets.map(asset => unchangedCopy(asset, oldCaches)));
    const cache = await caches.open(cacheName);
    await cache.addAll(assets
        .filter((_, index) => !copies[index])
        .map(asset => new Request(asset.url, { integrity: asset.hash, cache: 'no-cache' })));
    await Promise.all(copies.map((copy, index) => copy && cache.put(assets[index].url, copy)));
}

// The response an older cache holds for the asset, when its SHA-256 is the one the manifest lists; else undefined. An HTML
// page is always asked from the server (an unchanged one answers 304): its headers, such as the Content-Security-Policy,
// come with it. A read that fails means a download too.
async function unchangedCopy({ url, hash }, oldCaches) {
    if (url.endsWith('.html')) {
        return undefined;
    }
    try {
        for (const name of oldCaches) {
            const kept = await caches.match(url, { cacheName: name });
            if (kept && await sha256(kept.clone()) === hash) {
                return kept;
            }
        }
    } catch (error) {
        console.warn('RSipe could not read an old file, so it downloads it.', error);
    }
    return undefined;
}

// As the manifest writes it: sha256-{base64}.
async function sha256(response) {
    const digest = await crypto.subtle.digest('SHA-256', await response.arrayBuffer());
    return `sha256-${btoa(String.fromCharCode(...new Uint8Array(digest)))}`;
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

const weekPath = '/app/week';
const groupsPath = '/app/account/groups';

// A push is a freezer reminder, { title, body }, or a group invitation, which also has { tag, invite } (the group, and
// the words of the buttons and the outcome: this file has no .resx). A browser demands a notification for every
// push. A reminder has one tag, so a new reminder takes the place of one that was not opened; an invitation has a tag
// per group. A photo import that ended and a new join request have { tag, opens }: a tag per job or one for all
// requests, and the page a tap opens (Home or People). All still
// sound (renotify). A tap on the notification opens `data.opens`, or the week page when it has none; an invitation has
// the buttons Accept and Decline.
function onPush(event) {
    let message = {};
    try {
        message = event.data?.json() ?? {};
    } catch (error) {
        console.warn('RSipe could not read a push.', error);
    }
    const invite = message.invite;
    const options = {
        body: message.body || '',
        icon: '/app/icons/rsipe-logo-192.png',
        tag: message.tag || 'rsipe-reminder',
        renotify: true,
    };
    if (invite) {
        options.actions = [{ action: 'accept', title: invite.accept }, { action: 'decline', title: invite.decline }];
        options.data = { opens: groupsPath, invite };
    } else if (typeof message.opens === 'string' && message.opens.startsWith('/app/')) {
        options.data = { opens: message.opens };
    }
    event.waitUntil(self.registration.showNotification(message.title || 'RSipe', options));
}

// A tap on a reminder opens the week page; a tap on an invitation opens the Groups page, and a button answers the
// invitation here; a tap on another notice opens the page it names. A window that shows the page already comes forward;
// any other window of the app keeps its page, so nothing typed there is lost.
function onNotificationClick(event) {
    event.notification.close();
    const data = event.notification.data;
    if (data?.invite && (event.action === 'accept' || event.action === 'decline')) {
        event.waitUntil(answerInvite(event.action, data.invite, event.notification.tag));
    } else {
        event.waitUntil(openPage(data?.opens ?? weekPath));
    }
}

async function openPage(path) {
    const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    const open = windows.find(client => new URL(client.url).pathname === path);
    return open ? open.focus() : self.clients.openWindow(path);
}

// Accepts or declines from the notification, with this device's session cookie (the API has no other token, and
// no CSRF check). The outcome is a notification of its own with no buttons, under the same tag: it takes the
// invitation's place. A tap on it opens the Groups page, also after a failure (offline, signed out, invite gone).
async function answerInvite(action, invite, tag) {
    const mine = `/api/v1/groups/${invite.groupId}/members/me`;
    let said = invite.failed;
    try {
        const response = action === 'accept'
            ? await fetch(`${mine}/accept`, { method: 'POST' })
            : await fetch(mine, { method: 'DELETE' });
        if (response.ok) {
            said = action === 'accept' ? invite.accepted : invite.declined;
        }
    } catch (error) {
        console.warn('RSipe could not answer an invitation.', error);
    }
    await self.registration.showNotification(said, {
        icon: '/app/icons/rsipe-logo-192.png',
        tag,
        renotify: true,
        data: { opens: groupsPath },
    });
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
