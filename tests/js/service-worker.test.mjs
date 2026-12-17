// Tests the messages of the service worker (src/RSipe.Client/wwwroot/service-worker.published.js): the
// tap on the update banner and the automatic apply. It runs the real file with a fake worker scope.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const workerScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/service-worker.published.js', import.meta.url), 'utf8');
const scope = 'https://rsipe.test/app/';

// Runs the worker once. windowUrls: the URLs of the windows that matchAll returns. keptPhotos: the URLs in the
// photo cache `rsipe-photos`. photoLookupFails: the cache lookup rejects.
function runWorker(windowUrls, { keptPhotos = [], photoLookupFails = false } = {}) {
    const listeners = {};
    const worker = { skipped: 0, waiting: [], networkCalls: [], openedCaches: [] };
    const photoCache = new Map(keptPhotos.map(url => [url, `kept ${url}`]));
    const self = {
        assetsManifest: { version: 'test', assets: [] },
        importScripts: () => {},
        addEventListener: (type, listener) => { listeners[type] = listener; },
        skipWaiting: () => { worker.skipped++; return Promise.resolve(); },
        origin: 'https://rsipe.test',
        URL,
        clients: { matchAll: async () => windowUrls.map(url => ({ url })) },
        fetch: async request => { worker.networkCalls.push(request.url); return `network ${request.url}`; },
        caches: {
            open: async name => {
                worker.openedCaches.push(name);
                return { match: async url => (name === 'rsipe-photos' ? photoCache.get(url) : undefined) };
            },
            match: async (url, options) => {
                if (photoLookupFails) {
                    throw new Error('The cache lookup failed.');
                }
                return options?.cacheName === 'rsipe-photos' ? photoCache.get(url) : undefined;
            },
        },
    };
    self.self = self;
    vm.runInNewContext(workerScript, self, { filename: 'service-worker.published.js' });

    // Sends a request to the worker. Returns whether it answered, and with what.
    worker.get = async (url, method = 'GET') => {
        let answer;
        listeners.fetch({
            request: { url, method, mode: 'no-cors' },
            respondWith: promise => { answer = promise; },
        });
        return { answered: answer !== undefined, response: await answer };
    };

    worker.message = async type => {
        const replies = [];
        const event = {
            data: { type },
            source: { postMessage: message => replies.push(message.type) },
            waitUntil: promise => worker.waiting.push(promise),
        };
        listeners.message(event);
        await Promise.all(worker.waiting);
        return replies;
    };
    return worker;
}

test('a tap (SKIP_WAITING) takes over whatever windows are open', async () => {
    const worker = runWorker([scope, `${scope}recipes`]);

    const replies = await worker.message('SKIP_WAITING');

    assert.equal(worker.skipped, 1);
    assert.deepEqual(replies, []);
});

test('APPLY_IF_ALONE takes over when one window of the app is open', async () => {
    const worker = runWorker([`${scope}recipes`]);

    const replies = await worker.message('APPLY_IF_ALONE');

    assert.equal(worker.skipped, 1);
    assert.deepEqual(replies, []);
});

test('APPLY_IF_ALONE stays waiting and answers NOT_APPLIED when two windows of the app are open', async () => {
    const worker = runWorker([`${scope}recipes`, `${scope}about`]);

    const replies = await worker.message('APPLY_IF_ALONE');

    assert.equal(worker.skipped, 0);
    assert.deepEqual(replies, ['NOT_APPLIED']);
});

test('APPLY_IF_ALONE does not count the install page or a share page', async () => {
    const worker = runWorker([`${scope}recipes`, 'https://rsipe.test/', 'https://rsipe.test/r/abc']);

    const replies = await worker.message('APPLY_IF_ALONE');

    assert.equal(worker.skipped, 1);
    assert.deepEqual(replies, []);
});

// Runs the worker with a fake registration and fake windows, and returns what a push and a tap on it did.
function runPushWorker(windows = []) {
    const listeners = {};
    const did = { shown: [], opened: [], focused: [], closed: 0 };
    const self = {
        assetsManifest: { version: 'test', assets: [] },
        importScripts: () => {},
        addEventListener: (type, listener) => { listeners[type] = listener; },
        origin: 'https://rsipe.test',
        URL,
        registration: { showNotification: async (title, options) => did.shown.push({ title, ...options }) },
        clients: {
            matchAll: async () => windows.map(url => ({ url, focus: async () => did.focused.push(url) })),
            openWindow: async url => did.opened.push(url),
        },
    };
    self.self = self;
    vm.runInNewContext(workerScript, self, { filename: 'service-worker.published.js' });

    const fire = async (type, event) => {
        const waiting = [];
        listeners[type]({ ...event, waitUntil: promise => waiting.push(promise) });
        await Promise.all(waiting);
        return did;
    };
    return {
        push: message => fire('push', { data: message === null ? null : { json: () => message } }),
        tap: () => fire('notificationclick', { notification: { close: () => { did.closed++; } } }),
    };
}

test('a push shows the title and the text the server sent', async () => {
    const did = await runPushWorker().push({ title: 'For tomorrow', body: 'Chicken: 2 portions' });

    assert.equal(did.shown.length, 1);
    assert.equal(did.shown[0].title, 'For tomorrow');
    assert.equal(did.shown[0].body, 'Chicken: 2 portions');
    assert.equal(did.shown[0].tag, 'rsipe-reminder');
});

test('a push without a message still shows a notification, as the browser demands', async () => {
    const did = await runPushWorker().push(null);

    assert.equal(did.shown[0].title, 'RSipe');
});

test('a tap on the notification brings the open week page forward', async () => {
    const did = await runPushWorker([`${scope}recipes`, `${scope}week`]).tap();

    assert.equal(did.closed, 1);
    assert.deepEqual(did.focused, [`${scope}week`]);
    assert.deepEqual(did.opened, []);
});

test('a tap on the notification opens the week page when no window shows it', async () => {
    const did = await runPushWorker([`${scope}recipes`]).tap();

    assert.deepEqual(did.opened, ['/app/week']);
    assert.deepEqual(did.focused, []);
});

test('another message does nothing', async () => {
    const worker = runWorker([`${scope}recipes`]);

    await worker.message('HELLO');

    assert.equal(worker.skipped, 0);
});

const photoUrl = 'https://rsipe.test/api/v1/recipes/5/photos/abcdefghijklmnopqrstuv/small';

test('a photo that was kept for offline use is answered from the photo cache, not the network', async () => {
    const worker = runWorker([], { keptPhotos: [photoUrl] });

    const { answered, response } = await worker.get(photoUrl);

    assert.equal(answered, true);
    assert.equal(response, `kept ${photoUrl}`);
    assert.deepEqual(worker.networkCalls, []);
});

test('a photo that was not kept goes to the network, and no photo cache is made for it', async () => {
    const worker = runWorker([]);

    const { answered, response } = await worker.get(photoUrl);

    assert.equal(answered, true);
    assert.equal(response, `network ${photoUrl}`);
    assert.deepEqual(worker.openedCaches, []);
});

test('a photo lookup that fails goes to the network', async () => {
    const worker = runWorker([], { keptPhotos: [photoUrl], photoLookupFails: true });

    const { response } = await worker.get(photoUrl);

    assert.equal(response, `network ${photoUrl}`);
});

test('other API calls and a POST to a photo path are left to the browser', async () => {
    const worker = runWorker([], { keptPhotos: [photoUrl] });

    assert.equal((await worker.get('https://rsipe.test/api/v1/recipes/5')).answered, false);
    assert.equal((await worker.get(photoUrl, 'POST')).answered, false);
    assert.deepEqual(worker.networkCalls, []);
});
