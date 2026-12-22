// The browser side of the offline recipe copies: an IndexedDB database that keeps the full text of each
// recipe on the start screen, so the recipe page, cooking mode and the shopping list work without a
// connection. .NET decides what to keep (Services/RecipeCopies.cs); this file only stores and reads what .NET asks
// for: the texts, and the photos it fetches. An ES module that .NET imports on first use with JSHost.ImportAsync
// (Services/BrowserRecipeCopies.cs), so a start that has no copy to keep or read loads nothing of it
// (docs/fast-start.md, rule 7).
//
// Two stores, so listing the copies never reads their texts: `meta` holds { id, version, translated, format, dish, box, stamp }
// (the names of the two photos, or ''; the recipe's content stamp), `details` holds the recipe's JSON text under its id. A copy is written in one
// transaction over both, so it is whole or not there at all (the browser undoes a write that fails, for example on a
// full disk). A failed call rejects; .NET catches it, reports it once and stops using the copies.
//
// The photos of those recipes are files in the Cache API, in the cache `rsipe-photos`, each under the path of the API call
// that returns it. The service worker (service-worker.published.js) answers that call from this cache first, so no <img>
// knows about it. The cache has the same name there.

const DB_NAME = 'rsipe-copies';
const DB_VERSION = 1;
const META = 'meta';
const DETAILS = 'details';
const PHOTOS = 'rsipe-photos';

let opening = null;

function open() {
    if (!opening) {
        opening = new Promise((resolve, reject) => {
            if (!globalThis.indexedDB) {
                reject(new Error('IndexedDB is not available in this browser.'));
                return;
            }

            const request = globalThis.indexedDB.open(DB_NAME, DB_VERSION);
            request.onupgradeneeded = () => {
                request.result.createObjectStore(META, { keyPath: 'id' });
                request.result.createObjectStore(DETAILS);
            };
            request.onsuccess = () => {
                const db = request.result;
                // The browser closed the connection (another tab upgrades, or the storage was cleared): open again next time.
                db.onclose = () => { opening = null; };
                db.onversionchange = () => { db.close(); opening = null; };
                resolve(db);
            };
            request.onerror = () => reject(request.error ?? new Error('IndexedDB could not be opened.'));
            request.onblocked = () => reject(new Error('IndexedDB is blocked by another tab.'));
        });
        // A failed open is tried again by the next call.
        opening.catch(() => { opening = null; });
    }

    return opening;
}

function result(request) {
    return new Promise((resolve, reject) => {
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });
}

function finished(transaction) {
    return new Promise((resolve, reject) => {
        transaction.oncomplete = () => resolve();
        transaction.onerror = () => reject(transaction.error);
        transaction.onabort = () => reject(transaction.error ?? new Error('The transaction was aborted.'));
    });
}

/**
 * The copies that are kept, as one line per recipe: the id, the version, 1 when the copy holds a translation, the format of its
 * text, the names of the dish and box photo (empty when there is none), the content stamp and the notes stamp, separated by tabs.
 * @returns {Promise<string>}
 */
export async function list() {
    const db = await open();
    const rows = await result(db.transaction(META, 'readonly').objectStore(META).getAll());
    return rows.map(row => `${row.id}\t${row.version}\t${row.translated ? 1 : 0}\t${row.format}\t${row.dish ?? ''}\t${row.box ?? ''}\t${row.stamp ?? 0}\t${row.notes ?? '0'}`).join('\n');
}

/**
 * The text of a copy of this format, or null when there is none or the copy has another format. One transaction over both stores,
 * so the format and the text are of the same write.
 * @param {number} id
 * @param {number} format
 * @returns {Promise<string | null>}
 */
export async function get(id, format) {
    const db = await open();
    const transaction = db.transaction([META, DETAILS], 'readonly');
    const [meta, text] = await Promise.all([
        result(transaction.objectStore(META).get(id)),
        result(transaction.objectStore(DETAILS).get(id)),
    ]);
    return meta?.format === format && typeof text === 'string' ? text : null;
}

/**
 * Keeps a copy, in place of an older one.
 * @param {number} id
 * @param {number} version
 * @param {boolean} translated
 * @param {number} format
 * @param {string} dish The name of the dish photo, or ''.
 * @param {string} box The name of the box photo, or ''.
 * @param {number} stamp The recipe's content stamp.
 * @param {string} notes The stamp of the notes in the copy.
 * @param {string} json
 * @returns {Promise<void>}
 */
export async function put(id, version, translated, format, dish, box, stamp, notes, json) {
    const db = await open();
    const transaction = db.transaction([META, DETAILS], 'readwrite');
    transaction.objectStore(META).put({ id, version, translated, format, dish, box, stamp, notes });
    transaction.objectStore(DETAILS).put(json, id);
    await finished(transaction);
}

/**
 * Deletes a copy.
 * @param {number} id
 * @returns {Promise<void>}
 */
export async function remove(id) {
    const db = await open();
    const transaction = db.transaction([META, DETAILS], 'readwrite');
    transaction.objectStore(META).delete(id);
    transaction.objectStore(DETAILS).delete(id);
    await finished(transaction);
}

/**
 * Deletes every copy.
 * @returns {Promise<void>}
 */
export async function clear() {
    const db = await open();
    const transaction = db.transaction([META, DETAILS], 'readwrite');
    transaction.objectStore(META).clear();
    transaction.objectStore(DETAILS).clear();
    await finished(transaction);
}

/**
 * Deletes every kept photo. A photo that is still on its way goes into the cache object it opened before, which no name reaches
 * any more, so it can't outlive the call.
 * @returns {Promise<void>}
 */
export async function clearPhotos() {
    // No Cache API: nothing was ever kept.
    if (globalThis.caches)
        await globalThis.caches.delete(PHOTOS);
}

function photoCache() {
    if (!globalThis.caches)
        throw new Error('The Cache API is not available in this browser.');

    return globalThis.caches.open(PHOTOS);
}

/**
 * The photos that are kept, as one path per line (for example /api/v1/recipes/5/photos/{name}/small).
 * @returns {Promise<string>}
 */
export async function listPhotos() {
    const cache = await photoCache();
    return (await cache.keys()).map(request => new URL(request.url).pathname).join('\n');
}

/**
 * Fetches a photo and keeps it as the answer to its own path. Only a 200 is kept.
 * @param {string} path
 * @returns {Promise<number>} The HTTP status of the call, or 0 when it could not be made or its body did not arrive (no
 * connection). A browser that refuses to store the photo rejects instead.
 */
export async function keepPhoto(path) {
    // Opened before the call, so a clearPhotos() while the photo is on its way deletes the cache this one goes into.
    const cache = await photoCache();
    let response;
    let body;
    try {
        response = await fetch(path, { credentials: 'same-origin' });
        if (response.status !== 200)
            return response.status;

        // The body is read here, so a connection that drops while it arrives is a failed call, not a refused store.
        body = await response.blob();
    } catch {
        return 0;
    }

    await cache.put(path, new Response(body, { headers: response.headers }));
    return 200;
}

/**
 * Deletes a kept photo.
 * @param {string} path
 * @returns {Promise<void>}
 */
export async function removePhoto(path) {
    const cache = await photoCache();
    await cache.delete(path);
}
