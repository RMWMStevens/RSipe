// The browser side of the offline recipe copies: an IndexedDB database that keeps the full text of each
// recipe on the start screen, so the recipe page, cooking mode and the shopping list work without a
// connection. .NET decides what to keep (Services/RecipeCopies.cs); this file only stores and reads
// texts. An ES module that .NET imports on first use with JSHost.ImportAsync
// (Services/BrowserRecipeCopies.cs), so a start that has no copy to keep or read loads nothing of it
// (docs/fast-start.md, rule 7).
//
// Two stores, so listing the copies never reads their texts: `meta` holds { id, version, translated, format },
// `details` holds the recipe's JSON text under its id. A copy is written in one transaction over both, so
// it is whole or not there at all (the browser undoes a write that fails, for example on a full disk).
// A failed call rejects; .NET catches it, reports it once and stops using the copies.

const DB_NAME = 'rsipe-copies';
const DB_VERSION = 1;
const META = 'meta';
const DETAILS = 'details';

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
 * The copies that are kept, as one line per recipe: the id, the version, 1 when the copy holds a translation, and the format of its
 * text, separated by tabs.
 * @returns {Promise<string>}
 */
export async function list() {
    const db = await open();
    const rows = await result(db.transaction(META, 'readonly').objectStore(META).getAll());
    return rows.map(row => `${row.id}\t${row.version}\t${row.translated ? 1 : 0}\t${row.format}`).join('\n');
}

/**
 * The text of a copy, or null when there is none.
 * @param {number} id
 * @returns {Promise<string | null>}
 */
export async function get(id) {
    const db = await open();
    const text = await result(db.transaction(DETAILS, 'readonly').objectStore(DETAILS).get(id));
    return typeof text === 'string' ? text : null;
}

/**
 * Keeps a copy, in place of an older one.
 * @param {number} id
 * @param {number} version
 * @param {boolean} translated
 * @param {number} format
 * @param {string} json
 * @returns {Promise<void>}
 */
export async function put(id, version, translated, format, json) {
    const db = await open();
    const transaction = db.transaction([META, DETAILS], 'readwrite');
    transaction.objectStore(META).put({ id, version, translated, format });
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
