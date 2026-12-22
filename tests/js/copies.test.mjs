// Tests the photo functions of src/RSipe.Client/wwwroot/js/copies.js: what is kept, what the status says, and what refuses.
// It runs the real file with fakes for the Cache API and fetch; the real browser is checked with Playwright (docs/features/offline-recipes.md).
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/copies.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const copies = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);

// The Cache API in memory: caches.open(name) gives a cache with put, keys and delete.
function fakeCaches() {
    const stores = new Map();
    const caches = {
        stores,
        open: async name => {
            if (!stores.has(name)) stores.set(name, new Map());
            const store = stores.get(name);
            return {
                put: async (path, response) => {
                    if (caches.refuse) throw new DOMException('The quota has been exceeded.', 'QuotaExceededError');
                    store.set(path, response);
                },
                keys: async () => [...store.keys()].map(path => ({ url: `http://localhost${path}` })),
                delete: async path => store.delete(path),
            };
        },
        delete: async name => stores.delete(name),
        refuse: false,
    };
    return caches;
}

const path = '/api/v1/recipes/5/photos/abcdefghijklmnopqrstuv/small';

// What fetch gives: a status, the headers and a body that arrives with blob().
const answer = (status, { body = async () => new Blob(['jpeg']) } = {}) => ({ status, headers: new Headers({ 'Content-Type': 'image/jpeg' }), blob: body });

test('keepPhoto keeps a 200 under its path and lists it', async () => {
    globalThis.caches = fakeCaches();
    globalThis.fetch = async () => answer(200);

    assert.equal(await copies.keepPhoto(path), 200);

    assert.equal(await copies.listPhotos(), path);
    // What the service worker answers with: the body and the type.
    const stored = globalThis.caches.stores.get('rsipe-photos').get(path);
    assert.equal(await stored.text(), 'jpeg');
    assert.equal(stored.headers.get('Content-Type'), 'image/jpeg');
});

test('keepPhoto keeps nothing for another status and gives the status back', async () => {
    globalThis.caches = fakeCaches();
    for (const status of [401, 403, 404, 503]) {
        globalThis.fetch = async () => answer(status);
        assert.equal(await copies.keepPhoto(path), status);
    }

    assert.equal(await copies.listPhotos(), '');
});

test('keepPhoto gives 0 when the call can not be made', async () => {
    globalThis.caches = fakeCaches();
    globalThis.fetch = async () => { throw new TypeError('Failed to fetch'); };

    assert.equal(await copies.keepPhoto(path), 0);
    assert.equal(await copies.listPhotos(), '');
});

test('keepPhoto gives 0, not a refusal, when the connection drops while the body arrives', async () => {
    globalThis.caches = fakeCaches();
    globalThis.fetch = async () => answer(200, { body: async () => { throw new TypeError('network error'); } });

    assert.equal(await copies.keepPhoto(path), 0);
    assert.equal(await copies.listPhotos(), '');
});

test('keepPhoto rejects when the browser refuses to store', async () => {
    globalThis.caches = fakeCaches();
    globalThis.caches.refuse = true;
    globalThis.fetch = async () => answer(200);

    await assert.rejects(copies.keepPhoto(path), /quota/);
});

test('the photo functions reject when there is no Cache API', async () => {
    globalThis.caches = undefined;

    await assert.rejects(copies.listPhotos(), /Cache API/);
    await assert.rejects(copies.keepPhoto(path), /Cache API/);
});

test('removePhoto deletes one photo and leaves the others', async () => {
    globalThis.caches = fakeCaches();
    globalThis.fetch = async () => answer(200);
    const other = '/api/v1/recipes/5/photos/abcdefghijklmnopqrstuv';
    await copies.keepPhoto(path);
    await copies.keepPhoto(other);

    await copies.removePhoto(path);

    assert.equal(await copies.listPhotos(), other);
});

test('clearPhotos deletes every kept photo, also when there is no Cache API', async () => {
    globalThis.caches = fakeCaches();
    globalThis.fetch = async () => answer(200);
    await copies.keepPhoto(path);

    await copies.clearPhotos();
    assert.equal(globalThis.caches.stores.has('rsipe-photos'), false);

    globalThis.caches = undefined;
    await copies.clearPhotos();
});

test('a photo that is on its way when the photos are cleared does not come back', async () => {
    globalThis.caches = fakeCaches();
    let arrive;
    globalThis.fetch = () => new Promise(resolve => { arrive = resolve; });
    const pending = copies.keepPhoto(path);
    await new Promise(resolve => setImmediate(resolve));

    await copies.clearPhotos();
    arrive(answer(200));
    await pending;

    assert.equal(globalThis.caches.stores.has('rsipe-photos'), false);
});

// IndexedDB in memory, as far as copies.js uses it: open() with an upgrade, and transactions over object stores whose
// requests answer on a later tick and whose transaction completes after the writes.
function fakeIndexedDb() {
    const stores = new Map();
    const later = callback => setTimeout(callback, 0);
    const objectStore = name => {
        const { keyPath, data } = stores.get(name);
        const request = work => {
            const asked = {};
            later(() => {
                asked.result = work();
                asked.onsuccess?.();
            });
            return asked;
        };
        return {
            get: key => request(() => data.get(key)),
            getAll: () => request(() => [...data.values()]),
            put: (value, key) => request(() => { data.set(keyPath ? value[keyPath] : key, value); }),
            delete: key => request(() => { data.delete(key); }),
            clear: () => request(() => { data.clear(); }),
        };
    };
    const db = {
        createObjectStore: (name, options) => stores.set(name, { keyPath: options?.keyPath, data: new Map() }),
        transaction: () => {
            const transaction = { objectStore };
            later(() => later(() => transaction.oncomplete?.()));
            return transaction;
        },
    };
    return {
        open: () => {
            const asked = { result: db };
            later(() => {
                asked.onupgradeneeded?.();
                asked.onsuccess?.();
            });
            return asked;
        },
    };
}

test('get gives the text only for the format the copy was kept in', async () => {
    globalThis.indexedDB = fakeIndexedDb();

    await copies.put(5, 1, false, 7, '', '', 0, '0', '{"id":5}');

    assert.equal(await copies.get(5, 7), '{"id":5}');
    assert.equal(await copies.get(5, 8), null);
    assert.equal(await copies.get(6, 7), null);
});
