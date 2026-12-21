
export const LARGE_EDGE = 1600;
export const SMALL_EDGE = 320;
export const LARGE_BYTES = 800 * 1024;
export const SMALL_BYTES = 120 * 1024;
export const BUNDLE_TYPE = 'application/vnd.rsipe.photo';

export const IMPORT_TYPE = 'application/vnd.rsipe.import-photos';
export const IMPORT_MAX_PHOTOS = 3;
export const IMPORT_BYTES = { 1: 800 * 1024, 2: 480 * 1024, 3: 320 * 1024 };

const QUALITIES = [0.85, 0.75, 0.65, 0.55, 0.45, 0.35];
const SHRINK = 0.85;
const MAX_SHRINKS = 6;

export function fitSize(width, height, maxEdge) {
    const scale = Math.min(1, maxEdge / Math.max(width, height));
    return { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
}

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

function isKept(marker, bytes, position, length) {
    if (marker === 0xE0) {
        return length >= 7 && bytes[position + 2] === 0x4A && bytes[position + 3] === 0x46
            && bytes[position + 4] === 0x49 && bytes[position + 5] === 0x46 && bytes[position + 6] === 0x00;
    }

    return marker === 0xDB || marker === 0xC4 || marker === 0xDD || marker === 0xDA || (marker >= 0xC0 && marker <= 0xC2);
}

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

export function packBundle(large, small) {
    const body = new Uint8Array(4 + large.length + small.length);
    new DataView(body.buffer).setUint32(0, large.length, false);
    body.set(large, 4);
    body.set(small, 4 + large.length);
    return body;
}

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

export function create(env) {
    let lastHandle = 0;
    const items = new Map();
    const importPhotos = new Map();

    function toJpeg(canvas, quality) {
        return new Promise((resolve, reject) => {
            canvas.toBlob(blob => {
                if (blob === null) {
                    reject(new Error('The browser could not encode the photo.'));
                } else {
                    blob.arrayBuffer().then(buffer => resolve(new Uint8Array(buffer)), reject);
                }
            }, 'image/jpeg', quality);
        });
    }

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
                if (input) {
                    input.value = '';
                }
            }
        },

        release(handle) {
            const item = items.get(handle);
            if (item) {
                env.URL.revokeObjectURL(item.previewUrl);
                items.delete(handle);
            }
        },

        async upload(handle, url) {
            const item = items.get(handle);
            if (!item) {
                return '0\t';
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

        async addImportPhotos(inputId, room) {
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

        removeImportPhoto(handle) {
            const item = importPhotos.get(handle);
            if (item) {
                env.URL.revokeObjectURL(item.previewUrl);
                importPhotos.delete(handle);
            }
        },

        async sendImportPhotos(url, language, handlesCsv) {
            const handles = handlesCsv.split(',').filter(handle => handle.length > 0);
            if (handles.length === 0) {
                return '';
            }
            if (handles.length > IMPORT_MAX_PHOTOS) {
                return '+';
            }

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

export const prepare = inputId => inBrowser().prepare(inputId);
export const release = handle => inBrowser().release(handle);
export const upload = (handle, url) => inBrowser().upload(handle, url);
export const addImportPhotos = (inputId, room) => inBrowser().addImportPhotos(inputId, room);
export const removeImportPhoto = handle => inBrowser().removeImportPhoto(handle);
export const sendImportPhotos = (url, language, handles) => inBrowser().sendImportPhotos(url, language, handles);
