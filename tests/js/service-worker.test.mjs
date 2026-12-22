// Tests the service worker (src/RSipe.Client/wwwroot/service-worker.published.js): the install, the tap on the update banner,
// the automatic apply, the pushes and the taps on them, and the kept photos. It runs the real file with a fake worker scope.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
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

// Runs the worker with a fake registration and fake windows, and returns what a push and a tap on it did. The
// worker's own calls to the API answer with `status`, or fail when `offline` is set.
function runPushWorker(windows = [], { status = 200, offline = false } = {}) {
    const listeners = {};
    const did = { shown: [], opened: [], focused: [], closed: 0, fetched: [] };
    const self = {
        assetsManifest: { version: 'test', assets: [] },
        importScripts: () => {},
        addEventListener: (type, listener) => { listeners[type] = listener; },
        origin: 'https://rsipe.test',
        URL,
        console: { ...console, warn: () => {} },
        fetch: async (path, options) => {
            did.fetched.push(`${options.method} ${path}`);
            if (offline) {
                throw new TypeError('Failed to fetch');
            }
            return { ok: status < 300, status };
        },
        // The options are copied through JSON, so a test compares them with plain objects (the worker runs in its own realm).
        registration: { showNotification: async (title, options) => did.shown.push({ title, ...JSON.parse(JSON.stringify(options)) }) },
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
        // A tap on the notification, or on one of its buttons (`action`). `shown` is what the notification was shown with.
        tap: (shown = {}, action = '') => fire('notificationclick', {
            action,
            notification: { close: () => { did.closed++; }, data: shown.data, tag: shown.tag },
        }),
    };
}

const invitePush = {
    title: 'You are invited to Home',
    body: 'With Anna and Ben.',
    tag: 'rsipe-invite-3',
    invite: { groupId: 3, accept: 'Accept', decline: 'Decline', accepted: 'You are now in Home.', declined: 'Invitation declined.', failed: 'Your answer did not reach RSipe.' },
};

// Shows the invitation, and returns what it was shown with and the worker to tap it on.
async function shownInvitation(windows, options) {
    const worker = runPushWorker(windows, options);
    const did = await worker.push(invitePush);
    return { worker, did, shown: did.shown[0] };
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

test('an invitation shows its title, its text, a tag of its own per group and the buttons Accept and Decline', async () => {
    const { shown } = await shownInvitation();

    assert.equal(shown.title, 'You are invited to Home');
    assert.equal(shown.body, 'With Anna and Ben.');
    assert.equal(shown.tag, 'rsipe-invite-3');
    assert.deepEqual(shown.actions, [{ action: 'accept', title: 'Accept' }, { action: 'decline', title: 'Decline' }]);
});

test('a reminder has no buttons, and a tap on it still opens the week page', async () => {
    const did = await runPushWorker().push({ title: 'For tomorrow', body: 'Chicken: 2 portions' });

    assert.equal(did.shown[0].actions, undefined);
    assert.equal(did.shown[0].data, undefined);
});

test('a tap on the invitation opens the Groups page, and brings an open one forward', async () => {
    const { worker, shown } = await shownInvitation([`${scope}recipes`]);
    const opened = await worker.tap(shown);
    assert.deepEqual(opened.opened, ['/app/account/groups']);
    assert.deepEqual(opened.fetched, []);

    const open = await shownInvitation([`${scope}account/groups`]);
    const focused = await open.worker.tap(open.shown);
    assert.deepEqual(focused.focused, [`${scope}account/groups`]);
    assert.deepEqual(focused.opened, []);
});

test('Accept answers with this device\'s session and shows the outcome with no buttons, in the invitation\'s place', async () => {
    const { worker, shown } = await shownInvitation();

    const did = await worker.tap(shown, 'accept');

    assert.equal(did.closed, 1);
    assert.deepEqual(did.fetched, ['POST /api/v1/groups/3/members/me/accept']);
    assert.deepEqual(did.opened, []);
    const outcome = did.shown[1];
    assert.equal(outcome.title, 'You are now in Home.');
    assert.equal(outcome.tag, 'rsipe-invite-3');
    assert.equal(outcome.actions, undefined);
    assert.deepEqual(outcome.data, { opens: '/app/account/groups' });
});

test('Decline answers, and shows that the invitation is declined', async () => {
    const { worker, shown } = await shownInvitation();

    const did = await worker.tap(shown, 'decline');

    assert.deepEqual(did.fetched, ['DELETE /api/v1/groups/3/members/me']);
    assert.equal(did.shown[1].title, 'Invitation declined.');
});

for (const [name, options] of [['offline', { offline: true }], ['signed out', { status: 401 }], ['gone', { status: 404 }]]) {
    for (const action of ['accept', 'decline']) {
        test(`${action} while ${name} says so, and a tap on that opens the Groups page`, async () => {
            const { worker, shown } = await shownInvitation([], options);

            const did = await worker.tap(shown, action);

            const outcome = did.shown[1];
            assert.equal(outcome.title, 'Your answer did not reach RSipe.');
            assert.equal(outcome.actions, undefined);
            assert.deepEqual(outcome.data, { opens: '/app/account/groups' });

            const tapped = await worker.tap(outcome);
            assert.deepEqual(tapped.opened, ['/app/account/groups']);
        });
    }
}

const importPush = { title: 'Recipe ready to check', body: 'Tomato soup', tag: 'rsipe-import-5', opens: '/app/' };

test('a photo import push shows its tag and no buttons, and a tap opens Home or brings an open Home forward', async () => {
    const worker = runPushWorker([`${scope}recipes`]);
    const did = await worker.push(importPush);
    const shown = did.shown[0];

    assert.equal(shown.title, 'Recipe ready to check');
    assert.equal(shown.tag, 'rsipe-import-5');
    assert.equal(shown.actions, undefined);
    assert.deepEqual(shown.data, { opens: '/app/' });
    assert.deepEqual((await worker.tap(shown)).opened, ['/app/']);

    const open = runPushWorker([scope]);
    const focused = await open.tap((await open.push(importPush)).shown[0]);
    assert.deepEqual(focused.focused, [scope]);
    assert.deepEqual(focused.opened, []);
});

test('a push that asks to open a page outside the app is shown, and a tap opens the week page', async () => {
    const worker = runPushWorker();
    const shown = (await worker.push({ title: 'x', body: 'y', opens: 'https://example.com/' })).shown[0];

    assert.equal(shown.data, undefined);
    assert.deepEqual((await worker.tap(shown)).opened, ['/app/week']);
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

const hashOf = text => `sha256-${createHash('sha256').update(text).digest('base64')}`;
const urlOf = name => `https://rsipe.test/app/${name}`;

// Runs the worker's install. `files`: the new version's files, name to content. `old`: the caches of older versions, cache
// name to name to content. `failing`: names the server does not answer. `unreadable`: the old caches can't be read.
// Returns the names downloaded, the new cache's content by name, and whether the install failed.
async function install(files, { old = {}, failing = [], unreadable = false } = {}) {
    const listeners = {};
    const stores = new Map(Object.entries(old).map(([cache, content]) =>
        [cache, new Map(Object.entries(content).map(([name, text]) => [urlOf(name), text]))]));
    const downloaded = [];
    const open = name => {
        if (!stores.has(name)) {
            stores.set(name, new Map());
        }
        const store = stores.get(name);
        return {
            addAll: async requests => {
                const answers = requests.map(request => {
                    const file = request.url.slice(urlOf('').length);
                    assert.equal(request.integrity, hashOf(files[file]));
                    assert.equal(request.cache, 'no-cache');
                    downloaded.push(file);
                    if (failing.includes(file)) {
                        throw new TypeError(`Failed to fetch ${file}`);
                    }
                    return [request.url, files[file]];
                });
                answers.forEach(([url, text]) => store.set(url, text));
            },
            put: async (url, response) => store.set(url, await response.text()),
        };
    };
    const self = {
        assetsManifest: { version: 'new', assets: Object.entries(files).map(([name, text]) => ({ url: `app/${name}`, hash: hashOf(text) })) },
        importScripts: () => {},
        addEventListener: (type, listener) => { listeners[type] = listener; },
        origin: 'https://rsipe.test',
        URL,
        Request,
        Response,
        crypto,
        btoa,
        console: { ...console, warn: () => {} },
        caches: {
            keys: async () => [...stores.keys()],
            open: async name => open(name),
            match: async (url, { cacheName }) => {
                if (unreadable) {
                    throw new Error('The cache lookup failed.');
                }
                const text = stores.get(cacheName)?.get(url);
                return text === undefined ? undefined : new Response(text);
            },
        },
    };
    self.self = self;
    vm.runInNewContext(workerScript, self, { filename: 'service-worker.published.js' });

    const waiting = [];
    listeners.install({ waitUntil: promise => waiting.push(promise) });
    const [outcome] = await Promise.allSettled(waiting);
    const cached = Object.fromEntries([...(stores.get('offline-cache-new') ?? [])].map(([url, text]) => [url.slice(urlOf('').length), text]));
    return { downloaded: downloaded.sort(), cached, failed: outcome.status === 'rejected', stores };
}

const newFiles = { 'a.js': 'same', 'b.css': 'new style', 'index.html': '<p>page</p>' };
const oldCache = { 'offline-cache-old': { 'a.js': 'same', 'b.css': 'old style', 'index.html': '<p>page</p>' } };

test('an update copies the files with the same content, and downloads the changed ones and the pages', async () => {
    const did = await install(newFiles, { old: oldCache });

    assert.deepEqual(did.downloaded, ['b.css', 'index.html']);
    assert.deepEqual(did.cached, newFiles);
    assert.equal(did.failed, false);
});

test('a first install downloads every file', async () => {
    const did = await install(newFiles);

    assert.deepEqual(did.downloaded, ['a.js', 'b.css', 'index.html']);
    assert.deepEqual(did.cached, newFiles);
});

test('a damaged file in the old cache is downloaded, not copied', async () => {
    const did = await install(newFiles, { old: { 'offline-cache-old': { 'a.js': 'damaged', 'b.css': 'new style' } } });

    assert.deepEqual(did.downloaded, ['a.js', 'index.html']);
    assert.deepEqual(did.cached, newFiles);
});

test('an old cache that can\'t be read means a download, not a failed update', async () => {
    const did = await install(newFiles, { old: oldCache, unreadable: true });

    assert.deepEqual(did.downloaded, ['a.js', 'b.css', 'index.html']);
    assert.equal(did.failed, false);
});

test('an update with a failed download fails, writes nothing and leaves the old cache as it was', async () => {
    const did = await install(newFiles, { old: oldCache, failing: ['b.css'] });

    assert.equal(did.failed, true);
    assert.deepEqual(did.cached, {});
    assert.deepEqual([...did.stores.get('offline-cache-old').values()], ['same', 'old style', '<p>page</p>']);
});

test('other API calls and a POST to a photo path are left to the browser', async () => {
    const worker = runWorker([], { keptPhotos: [photoUrl] });

    assert.equal((await worker.get('https://rsipe.test/api/v1/recipes/5')).answered, false);
    assert.equal((await worker.get(photoUrl, 'POST')).answered, false);
    assert.deepEqual(worker.networkCalls, []);
});
