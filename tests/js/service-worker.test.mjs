// Tests the messages of the service worker (src/RSipe.Client/wwwroot/service-worker.published.js): the
// tap on the update banner and the automatic apply. It runs the real file with a fake worker scope.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const workerScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/service-worker.published.js', import.meta.url), 'utf8');
const scope = 'https://rsipe.test/app/';

// Runs the worker once. windowUrls: the URLs of the windows that matchAll returns.
function runWorker(windowUrls) {
    const listeners = {};
    const worker = { skipped: 0, waiting: [] };
    const self = {
        assetsManifest: { version: 'test', assets: [] },
        importScripts: () => {},
        addEventListener: (type, listener) => { listeners[type] = listener; },
        skipWaiting: () => { worker.skipped++; return Promise.resolve(); },
        origin: 'https://rsipe.test',
        URL,
        clients: { matchAll: async () => windowUrls.map(url => ({ url })) },
    };
    self.self = self;
    vm.runInNewContext(workerScript, self, { filename: 'service-worker.published.js' });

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
    const worker = runWorker([`${scope}`, `${scope}recipes`]);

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

test('another message does nothing', async () => {
    const worker = runWorker([`${scope}recipes`]);

    await worker.message('HELLO');

    assert.equal(worker.skipped, 0);
});
