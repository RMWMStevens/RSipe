// The browser side of a recipe's photo: it turns a picked file into the two small JPEGs the server
// accepts and sends them. .NET can't decode an image, so this file does it. The bytes stay here:
// .NET holds a handle, and asks for the preview and the upload by it. The photo import (Photo tab of the
// import page) keeps the picked files here by handle, one per page, and sends them as one to three JPEGs
// of one recipe when .NET asks; .NET owns the list and the order. An ES module that .NET imports
// with JSHost.ImportAsync when page 1 of the editor opens, the member picks the first photo of an import, or a
// kept photo is shown, sent or deleted (Services/PhotoScript.cs), so a start with none loads nothing of it. tests/js/photo.test.mjs tests it, with fakes for the browser.
//
// The limits repeat RSipe.Lib's PhotoLimits; the server checks them again (JpegCheck).

export const LARGE_EDGE = 1600;
export const SMALL_EDGE = 320;
export const LARGE_BYTES = 800 * 1024;
export const SMALL_BYTES = 120 * 1024;
export const BUNDLE_TYPE = 'application/vnd.rsipe.photo';

// The photo import: at most 3 photos, and each is smaller the more there are, so the whole body stays under the 1 MiB request
// limit (Program.cs, rsipe-com-ssl.conf). The same as RSipe.Lib's ImportPhotos.
export const IMPORT_TYPE = 'application/vnd.rsipe.import-photos';
export const IMPORT_BYTES = { 1: 800 * 1024, 2: 480 * 1024, 3: 320 * 1024 };

// The photos that wait to be sent (Services/PendingPhotoStore.cs).
const PENDING_DB = 'rsipe-pending-photos';
const PENDING_STORE = 'photos';

// Tried from the best quality down; when even the last is too big, the picture shrinks and the steps run again.
const QUALITIES = [0.85, 0.75, 0.65, 0.55, 0.45, 0.35];
const SHRINK = 0.85;
const MAX_SHRINKS = 6;

/**
 * Scales a size down so its longer edge is at most maxEdge. A smaller picture stays as it is.
 * @param {number} width
 * @param {number} height
 * @param {number} maxEdge
 * @returns {{ width: number, height: number }}
 */
export function fitSize(width, height, maxEdge) {
    const scale = Math.min(1, maxEdge / Math.max(width, height));
    return { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
}

// Returns the position of the next marker's prefix after scan data: FF 00 is a stuffed byte, FF D0 to D7 a restart marker.
function skipScanData(bytes, position) {
    while (position < bytes.length) {
        if (bytes[position] !== 0xFF) {
            position++;
        } else if (position + 1 >= bytes.length) {
            return bytes.length;
        } else if (bytes[position + 1] === 0x00 || (bytes[position + 1] >= 0xD0 && bytes[position + 1] <= 0xD7)) {
            position += 2;
        } else if (bytes[position + 1] === 0xFF) {
            position++;
        } else {
            return position;
        }
    }

    return position;
}

// The segments the server accepts (JpegCheck): the quantization and Huffman tables, the restart interval,
// the scan header, the baseline, extended sequential and progressive frame headers, and an APP0 segment that is JFIF.
function isKept(marker, bytes, position, length) {
    if (marker === 0xE0) {
        return length >= 7 && bytes[position + 2] === 0x4A && bytes[position + 3] === 0x46
            && bytes[position + 4] === 0x49 && bytes[position + 5] === 0x46 && bytes[position + 6] === 0x00;
    }

    return marker === 0xDB || marker === 0xC4 || marker === 0xDD || marker === 0xDA || (marker >= 0xC0 && marker <= 0xC2);
}

/**
 * Copies a JPEG with only the segments the server accepts: it drops APP1 to APP15 (Exif, XMP, a colour
 * profile), comments, an APP0 that is not JFIF and any marker it does not know.
 * The browser's own encoder writes none or little of it, but the server refuses any, so this makes sure.
 * Throws when the bytes are not a well-formed JPEG.
 * @param {Uint8Array} bytes
 * @returns {Uint8Array}
 */
export function stripMetadata(bytes) {
    if (bytes.length < 4 || bytes[0] !== 0xFF || bytes[1] !== 0xD8) {
        throw new Error('Not a JPEG.');
    }

    const parts = [Uint8Array.of(0xFF, 0xD8)];
    let position = 2;
    let ended = false;
    while (position < bytes.length && !ended) {
        if (bytes[position] !== 0xFF) {
            throw new Error('Not a JPEG.');
        }

        while (position < bytes.length && bytes[position] === 0xFF) {
            position++;
        }

        const marker = bytes[position++];
        if (marker === 0xD9) {
            parts.push(Uint8Array.of(0xFF, 0xD9));
            ended = true;
        } else if (marker === 0x00 || marker === 0x01 || (marker >= 0xD0 && marker <= 0xD8) || position + 2 > bytes.length) {
            throw new Error('Not a JPEG.');
        } else {
            const length = (bytes[position] << 8) | bytes[position + 1];
            if (length < 2 || position + length > bytes.length) {
                throw new Error('Not a JPEG.');
            }

            const next = marker === 0xDA ? skipScanData(bytes, position + length) : position + length;
            if (isKept(marker, bytes, position, length)) {
                parts.push(Uint8Array.of(0xFF, marker), bytes.subarray(position, next));
            }

            position = next;
        }
    }

    if (!ended) {
        throw new Error('Not a JPEG.');
    }

    const result = new Uint8Array(parts.reduce((sum, part) => sum + part.length, 0));
    let offset = 0;
    for (const part of parts) {
        result.set(part, offset);
        offset += part.length;
    }

    return result;
}

/**
 * Joins the two versions into the body of an upload: the large version's length as four bytes
 * (big-endian), the large version, then the small one. The same format as RSipe.Lib's PhotoBundle.
 * @param {Uint8Array} large
 * @param {Uint8Array} small
 * @returns {Uint8Array}
 */
export function packBundle(large, small) {
    const body = new Uint8Array(4 + large.length + small.length);
    new DataView(body.buffer).setUint32(0, large.length, false);
    body.set(large, 4);
    body.set(small, 4 + large.length);
    return body;
}

/**
 * Joins the photos into the body of a photo import: each photo's length as four bytes (big-endian), then its bytes. The same
 * format as RSipe.Lib's ImportPhotos.
 * @param {Uint8Array[]} photos
 * @returns {Uint8Array}
 */
export function packPhotos(photos) {
    const body = new Uint8Array(photos.reduce((total, photo) => total + 4 + photo.length, 0));
    const view = new DataView(body.buffer);
    let position = 0;
    for (const photo of photos) {
        view.setUint32(position, photo.length, false);
        body.set(photo, position + 4);
        position += 4 + photo.length;
    }
    return body;
}

/**
 * Makes the functions on top of an environment, so a test can pass a fake browser.
 * @param {{
 *   document: any,
 *   URL: any,
 *   fetch: any,
 *   decode: (file: any) => Promise<{ width: number, height: number, draw: (context: any, width: number, height: number) => void }>,
 *   indexedDB: any,
 *   makeCanvas: (width: number, height: number) => any,
 * }} env
 */
export function create(env) {
    let lastHandle = 0;
    /** @type {Map<string, { body: Uint8Array, previewUrl: string }>} */
    const items = new Map();
    /** @type {Map<string, { file: any, previewUrl: string }>} The import's picked pages, by handle; .NET owns the list. */
    const importPhotos = new Map();

    // The dish photos that wait for a connection, in a database of their own, so a failure here leaves the offline copies
    // alone (js/copies.js). Each call opens and closes it: these calls are rare. Rejects when the browser has none or refuses.
    function pending(mode, run) {
        return new Promise((resolve, reject) => {
            const open = env.indexedDB.open(PENDING_DB, 1);
            open.onupgradeneeded = () => open.result.createObjectStore(PENDING_STORE);
            open.onerror = () => reject(open.error);
            open.onsuccess = () => {
                const db = open.result;
                const transaction = db.transaction(PENDING_STORE, mode);
                const request = run(transaction.objectStore(PENDING_STORE));
                transaction.oncomplete = () => {
                    db.close();
                    resolve(request.result);
                };
                transaction.onabort = () => {
                    db.close();
                    reject(transaction.error);
                };
            };
        });
    }

    // toDataURL encodes at once, on the page's own thread. toBlob waits for an idle page in Chromium and
    // forces the encode only after a time-out, which held the wait for seconds. "data:," (a canvas with no
    // pixels) or another type (a fallback) ends in the same error a null blob gave.
    async function toJpeg(canvas, quality) {
        const text = canvas.toDataURL('image/jpeg', quality);
        const comma = text.indexOf(',');
        if (comma < 0 || comma === text.length - 1 || !text.startsWith('data:image/jpeg')) {
            throw new Error('The browser could not encode the photo.');
        }

        // A plain loop, not Uint8Array.from with a callback: the callback runs once per byte on the page's own
        // thread, which on a photo with real detail costs more than the encode itself. push.js:64 uses the short
        // form, which is fine there for a short key.
        const binary = atob(text.slice(comma + 1));
        const bytes = new Uint8Array(binary.length);
        for (let index = 0; index < binary.length; index++) {
            bytes[index] = binary.charCodeAt(index);
        }

        return bytes;
    }

    // One version: at most maxEdge on its longer edge, and at most maxBytes after the metadata is stripped.
    async function makeVersion(image, maxEdge, maxBytes) {
        let { width, height } = fitSize(image.width, image.height, maxEdge);
        for (let shrinks = 0; shrinks <= MAX_SHRINKS; shrinks++) {
            const canvas = env.makeCanvas(width, height);
            image.draw(canvas.getContext('2d'), width, height);
            for (const quality of QUALITIES) {
                const bytes = stripMetadata(await toJpeg(canvas, quality));
                if (bytes.length <= maxBytes) {
                    return { bytes, width, height };
                }
            }

            width = Math.max(1, Math.floor(width * SHRINK));
            height = Math.max(1, Math.floor(height * SHRINK));
        }

        throw new Error('The photo does not fit in the size limit.');
    }

    return {
        // Reads the file picked in the input with this id and makes both versions. Returns "" when there is
        // no file, "!" when the browser can't read it; else the handle, the preview address (a blob: address
        // of the large version), and the large version's width and height, separated by tabs.
        async prepare(inputId) {
            const input = env.document.getElementById(inputId);
            const file = input?.files?.[0];
            if (!file) {
                return '';
            }

            try {
                const image = await env.decode(file);
                const large = await makeVersion(image, LARGE_EDGE, LARGE_BYTES);
                const small = await makeVersion(image, SMALL_EDGE, SMALL_BYTES);
                const previewUrl = env.URL.createObjectURL(new Blob([large.bytes], { type: 'image/jpeg' }));
                const handle = String(++lastHandle);
                items.set(handle, { body: packBundle(large.bytes, small.bytes), previewUrl });
                return [handle, previewUrl, large.width, large.height].join('\t');
            } catch {
                return '!';
            } finally {
                // So that picking the same file again fires a change.
                if (input) {
                    input.value = '';
                }
            }
        },

        // Forgets a prepared photo and frees its preview.
        release(handle) {
            const item = items.get(handle);
            if (item) {
                env.URL.revokeObjectURL(item.previewUrl);
                items.delete(handle);
            }
        },

        // Keeps a prepared photo on the device under the key, so it outlives the app. False when the browser refuses.
        async keep(handle, key) {
            const item = items.get(handle);
            if (!item) {
                return false;
            }

            try {
                await pending('readwrite', store => store.put(item.body, key));
                return true;
            } catch {
                return false;
            }
        },

        // Reads a kept photo back as a prepared one. Returns the handle and the preview address, separated by a tab, or ""
        // when the device has none under the key. Rejects when the read fails: the app then keeps the photo.
        async restore(key) {
            const body = await pending('readonly', store => store.get(key));
            if (!body) {
                return '';
            }

            const length = new DataView(body.buffer, body.byteOffset).getUint32(0, false);
            const previewUrl = env.URL.createObjectURL(new Blob([body.subarray(4, 4 + length)], { type: 'image/jpeg' }));
            const handle = String(++lastHandle);
            items.set(handle, { body, previewUrl });
            return handle + '\t' + previewUrl;
        },

        // Deletes the kept photo under the key, or every kept photo for an empty key.
        async discard(key) {
            try {
                await pending('readwrite', store => (key ? store.delete(key) : store.clear()));
            } catch {
                // The browser refuses the database. The app's list then names no such photo, so none is shown or sent.
            }
        },

        // Sends a prepared photo with PUT to the url. Returns the status code and the answer's text,
        // separated by a tab; the status is 0 when there was no answer.
        async upload(handle, url) {
            const item = items.get(handle);
            if (!item) {
                // Not '0\t': that says the server did not answer, and the app then checks whether it is offline.
                return '';
            }

            try {
                const response = await env.fetch(url, {
                    method: 'PUT',
                    headers: { 'Content-Type': BUNDLE_TYPE },
                    body: item.body,
                    credentials: 'same-origin',
                });
                const text = response.ok ? await response.text() : '';
                return `${response.status}\t${text}`;
            } catch {
                return '0\t';
            }
        },

        // The photo import, one page at a time: keeps the files picked in the input with this id, up to room more, each
        // with a preview address, and clears the input so the same file can be picked again. Returns the first line "over"
        // when the pick held more files than the room left (the first room files are kept), else "ok", then one line per
        // kept file: its handle and preview address, separated by a tab. Nothing is decoded yet: that happens at the send.
        addImportPhotos(inputId, room) {
            const input = env.document.getElementById(inputId);
            const files = [...(input?.files ?? [])];
            if (input) {
                input.value = '';
            }

            const kept = files.slice(0, Math.max(0, room));
            const added = kept.map(file => {
                const handle = String(++lastHandle);
                const previewUrl = env.URL.createObjectURL(file);
                importPhotos.set(handle, { file, previewUrl });
                return handle + '\t' + previewUrl;
            });
            return [files.length > kept.length ? 'over' : 'ok', ...added].join('\n');
        },

        // Forgets one picked page and frees its preview.
        removeImportPhoto(handle) {
            const item = importPhotos.get(handle);
            if (item) {
                env.URL.revokeObjectURL(item.previewUrl);
                importPhotos.delete(handle);
            }
        },

        // The photo import: shrinks the kept pages, in the order of the handles, to one JPEG each, as small as
        // IMPORT_BYTES says for their number, and sends them with POST to the url as one IMPORT_TYPE body, with the
        // picked language as the X-RSipe-Language header when there is one. Returns "!" when the browser can't read one or
        // a handle is unknown; else the status code (0 when there was no answer), the Retry-After header's text (empty when
        // none) and the answer's text, separated by tabs. The answer's text is read for 202 (the job) and 400 (the reason) only.
        // The pages stay kept, so a failed send can be tried again; .NET removes them when the job starts.
        async sendImportPhotos(url, language, handlesCsv) {
            const handles = handlesCsv.split(',');
            const photos = [];
            try {
                for (const handle of handles) {
                    const item = importPhotos.get(handle);
                    if (!item) {
                        return '!';
                    }
                    photos.push((await makeVersion(await env.decode(item.file), LARGE_EDGE, IMPORT_BYTES[handles.length])).bytes);
                }
            } catch {
                return '!';
            }

            try {
                const headers = { 'Content-Type': IMPORT_TYPE };
                if (language) {
                    headers['X-RSipe-Language'] = language;
                }
                const response = await env.fetch(url, {
                    method: 'POST',
                    headers,
                    body: packPhotos(photos),
                    credentials: 'same-origin',
                });
                const text = response.status === 202 || response.status === 400 ? await response.text() : '';
                return `${response.status}\t${response.headers?.get('Retry-After') ?? ''}\t${text}`;
            } catch {
                return '0\t\t';
            }
        },
    };
}

// Decodes with an <img>, which draws a photo upright by its orientation tag in every browser this app supports.
async function decodeFile(file) {
    const url = URL.createObjectURL(file);
    try {
        const image = new Image();
        image.src = url;
        await image.decode();
        return {
            width: image.naturalWidth,
            height: image.naturalHeight,
            draw(context, width, height) {
                // A transparent PNG becomes white, not black, in a JPEG.
                context.fillStyle = '#ffffff';
                context.fillRect(0, 0, width, height);
                context.imageSmoothingQuality = 'high';
                context.drawImage(image, 0, 0, width, height);
            },
        };
    } finally {
        URL.revokeObjectURL(url);
    }
}

let browser = null;

function inBrowser() {
    browser ??= create({
        document,
        URL,
        indexedDB: globalThis.indexedDB,
        fetch: (url, options) => fetch(url, options),
        decode: decodeFile,
        makeCanvas(width, height) {
            const canvas = document.createElement('canvas');
            canvas.width = width;
            canvas.height = height;
            return canvas;
        },
    });
    return browser;
}

// The functions .NET calls (Services/PhotoScript.cs).
export const prepare = inputId => inBrowser().prepare(inputId);
export const release = handle => inBrowser().release(handle);
export const upload = (handle, url) => inBrowser().upload(handle, url);
export const keep = (handle, key) => inBrowser().keep(handle, key);
export const restore = key => inBrowser().restore(key);
export const discard = key => inBrowser().discard(key);
export const addImportPhotos = (inputId, room) => inBrowser().addImportPhotos(inputId, room);
export const removeImportPhoto = handle => inBrowser().removeImportPhoto(handle);
export const sendImportPhotos = (url, language, handles) => inBrowser().sendImportPhotos(url, language, handles);
