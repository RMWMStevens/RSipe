// Tests src/RSipe.Client/wwwroot/js/photo.js, the browser side of a recipe's photo: sizes, the
// quality steps, the metadata strip, the upload body and the upload call, and the import's page list
// (add, remove, limit, order, send). It runs the real file with fakes for the browser; the real canvas
// and the orientation tag are checked in the browser (docs/features/photos.md).
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/photo.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const photo = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);
const { BUNDLE_TYPE, IMPORT_TYPE, LARGE_BYTES, LARGE_EDGE, SMALL_BYTES, SMALL_EDGE, create, fitSize, packBundle, packPhotos, stripMetadata } = photo;

// A synthetic JPEG with the markers of a real one: JFIF, a table, a frame, one scan with a stuffed byte and a restart marker.
// A typed array, because building a scan of 800 KB with spread and Array.from takes seconds.
function jpeg({ width = 640, height = 480, scanBytes = 64, extra = [] } = {}) {
    const head = [0xFF, 0xD8,
        0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
        ...extra,
        0xFF, 0xDB, 0x00, 0x43, 0x00, ...new Array(64).fill(1),
        0xFF, 0xC0, 0x00, 0x11, 0x08, height >> 8, height & 255, width >> 8, width & 255, 0x03, 0x01, 0x11, 0x00, 0x02, 0x11, 0x00, 0x03, 0x11, 0x00,
        0xFF, 0xDA, 0x00, 0x0C, 0x03, 0x01, 0x00, 0x02, 0x00, 0x03, 0x00, 0x00, 0x3F, 0x00,
        0xFF, 0x00, 0xFF, 0xD0];
    const bytes = new Uint8Array(head.length + scanBytes + 2);
    bytes.set(head);
    for (let index = 0; index < scanBytes; index++) {
        bytes[head.length + index] = (index % 200) + 1;
    }
    bytes.set([0xFF, 0xD9], head.length + scanBytes);
    return bytes;
}

const exif = [0xFF, 0xE1, 0x00, 0x08,0x45, 0x78, 0x69, 0x66, 0x00, 0x00];
const profile = [0xFF, 0xE2, 0x00, 0x06, 1, 2, 3, 4];
const comment = [0xFF, 0xFE, 0x00, 0x05, 0x68, 0x69, 0x21];

function hasMarker(bytes, marker) {
    for (let index = 0; index + 1 < bytes.length; index++) {
        if (bytes[index] === 0xFF && bytes[index + 1] === marker) {
            return true;
        }
    }

    return false;
}

test('fitSize scales the longer edge down to the limit, and never up', () => {
    assert.deepEqual(fitSize(4000, 3000, 1600), { width: 1600, height: 1200 });
    assert.deepEqual(fitSize(3000, 4000, 1600), { width: 1200, height: 1600 });
    assert.deepEqual(fitSize(800, 600, 1600), { width: 800, height: 600 });
    assert.deepEqual(fitSize(1600, 900, 1600), { width: 1600, height: 900 });
    assert.deepEqual(fitSize(10000, 1, 320), { width: 320, height: 1 });
});

test('stripMetadata drops Exif, profile and comment segments and keeps the rest', () => {
    const clean = stripMetadata(jpeg({ extra: [...exif, ...profile, ...comment] }));

    assert.deepEqual(clean, jpeg());
    for (const marker of [0xE1, 0xE2, 0xFE]) {
        assert.equal(hasMarker(clean, marker), false);
    }
    assert.equal(hasMarker(clean, 0xE0), true);
});

test('stripMetadata also drops an APP0 that is not JFIF and a marker the server does not know', () => {
    const notJfif = [0xFF, 0xE0, 0x00, 0x08, 0x4A, 0x46, 0x58, 0x58, 0x00, 0x10];
    const unknown = [0xFF, 0xF0, 0x00, 0x04, 1, 2];

    assert.deepEqual(stripMetadata(jpeg({ extra: [...notJfif, ...unknown] })), jpeg());
});

test('stripMetadata leaves a JPEG without metadata as it is', () => {
    assert.deepEqual(stripMetadata(jpeg({ scanBytes: 500 })), jpeg({ scanBytes: 500 }));
});

test('stripMetadata keeps a stuffed byte and a restart marker in the scan', () => {
    const clean = stripMetadata(jpeg({ extra: exif }));

    assert.equal(hasMarker(clean, 0x00), true);
    assert.equal(hasMarker(clean, 0xD0), true);
});

test('stripMetadata throws for bytes that are not a whole JPEG', () => {
    const whole = jpeg();
    for (const bytes of [new Uint8Array(0), Uint8Array.of(1, 2, 3, 4), whole.subarray(0, whole.length - 2), whole.subarray(0, 30)]) {
        assert.throws(() => stripMetadata(bytes), /Not a JPEG/);
    }
});

test('packBundle writes the large length, the large version, then the small one', () => {
    const body = packBundle(Uint8Array.of(1, 2, 3), Uint8Array.of(9, 8));

    assert.deepEqual([...body], [0, 0, 0, 3, 1, 2, 3, 9, 8]);
});

// A fake browser. The encoder's size follows the quality: sizes maps a quality to the bytes it makes.
// encodeFails holds the text toDataURL gives instead of a JPEG, for the failure test.
function fakeBrowser({ image = { width: 2400, height: 1200 }, sizes = () => 50, withExif = false, files = ['a-file'], decodeFails = false, encodeFails = null } = {}) {
    const calls = { canvases: [], qualities: [], created: [], revoked: [], fetches: [] };
    const input = { files, value: 'C:\\fakepath\\a.jpg' };
    const env = {
        document: { getElementById: id => (id === 'photo-input' ? input : null) },
        URL: {
            createObjectURL: blob => { calls.created.push(blob.size); return `blob:fake/${calls.created.length}`; },
            revokeObjectURL: url => calls.revoked.push(url),
        },
        fetch: async (url, options) => {
            calls.fetches.push({ url, options });
            if (env.fetchFails) {
                throw new TypeError('network');
            }
            const status = env.status ?? 200;
            return {
                status,
                ok: status < 300,
                text: async () => '{"name":"abc"}',
                headers: { get: name => (name === 'Retry-After' ? env.retryAfter ?? null : null) },
            };
        },
        decode: async file => {
            if (decodeFails) {
                throw new Error('cannot decode');
            }
            return { width: file?.width ?? image.width, height: file?.height ?? image.height, draw: () => {} };
        },
        makeCanvas(width, height) {
            const canvas = {
                width,
                height,
                getContext: () => ({}),
                toDataURL(type, quality) {
                    calls.qualities.push({ width, height, quality, type });
                    if (encodeFails !== null) {
                        return encodeFails;
                    }
                    const bytes = jpeg({ width, height, scanBytes: sizes(quality, width, height), extra: withExif ? exif : [] });
                    return `data:${type};base64,${Buffer.from(bytes).toString('base64')}`;
                },
            };
            calls.canvases.push(canvas);
            return canvas;
        },
    };
    return { env, calls, input };
}

test('prepare scales to the limits, makes both versions and returns the handle, preview and size', async () => {
    const { env, calls, input } = fakeBrowser();

    const answer = await create(env).prepare('photo-input');

    const [handle, preview, width, height] = answer.split('\t');
    assert.equal(handle, '1');
    assert.equal(preview, 'blob:fake/1');
    assert.equal(width, String(LARGE_EDGE));
    assert.equal(height, '800');
    // One large and one small version: the small one is made from the original, 320 by 160.
    assert.deepEqual(calls.canvases.map(canvas => [canvas.width, canvas.height]), [[1600, 800], [320, 160]]);
    assert.equal(calls.qualities.every(entry => entry.type === 'image/jpeg'), true);
    assert.equal(input.value, '', 'the input is cleared, so the same file can be picked again');
});

test('prepare takes the first quality that fits under the cap', async () => {
    // The large version is 900 KiB at 0.85, 700 KiB at 0.75; the small one fits at once.
    const sizes = (quality, width) => (width > SMALL_EDGE ? (quality >= 0.85 ? 900 * 1024 : 700 * 1024) : 50);
    const { env, calls } = fakeBrowser({ sizes });

    await create(env).prepare('photo-input');

    assert.deepEqual(calls.qualities.filter(entry => entry.width > SMALL_EDGE).map(entry => entry.quality), [0.85, 0.75]);
});

test('prepare shrinks the picture when no quality makes it fit', async () => {
    // Over the cap until the width is 1600 * 0.85 or less.
    const sizes = (quality, width) => (width > 1400 ? LARGE_BYTES + 1000 : 100);
    const { env, calls } = fakeBrowser({ sizes });

    const answer = await create(env).prepare('photo-input');

    const large = calls.canvases.filter(canvas => canvas.width > SMALL_EDGE).map(canvas => canvas.width);
    assert.deepEqual(large, [1600, 1360]);
    assert.equal(answer.split('\t')[2], '1360');
});

test('prepare gives up with "!" when the picture never fits', async () => {
    // One byte over the large cap in the scan alone: over the cap at every size and quality, and over the small cap too.
    const { env } = fakeBrowser({ sizes: () => LARGE_BYTES + 1, image: { width: 400, height: 300 } });

    assert.equal(await create(env).prepare('photo-input'), '!');
});

test('prepare never scales a small picture up', async () => {
    const { env, calls } = fakeBrowser({ image: { width: 300, height: 200 } });

    await create(env).prepare('photo-input');

    assert.deepEqual(calls.canvases.map(canvas => [canvas.width, canvas.height]), [[300, 200], [300, 200]]);
});

test('prepare answers with nothing for no file or another input, and "!" for a file the browser cannot read', async () => {
    assert.equal(await create(fakeBrowser({ files: [] }).env).prepare('photo-input'), '');
    assert.equal(await create(fakeBrowser().env).prepare('another-input'), '');
    assert.equal(await create(fakeBrowser({ decodeFails: true }).env).prepare('photo-input'), '!');
});

test('prepare clears the input also when the file cannot be read', async () => {
    const { env, input } = fakeBrowser({ decodeFails: true });

    await create(env).prepare('photo-input');

    assert.equal(input.value, '');
});

test('prepare and sendImportPhotos answer "!" when the browser gives no JPEG', async () => {
    // "data:," when the canvas has no pixels, another type when the browser falls back from JPEG.
    for (const bad of ['data:,', 'data:image/png;base64,iVBORw0KGgo=']) {
        assert.equal(await create(fakeBrowser({ encodeFails: bad }).env).prepare('photo-input'), '!');

        const { env, calls } = fakeBrowser({ files: ['a'], encodeFails: bad });
        const script = create(env);
        await script.addImportPhotos('photo-input', 3);
        assert.equal(await script.sendImportPhotos('/x', null, '1'), '!');
        assert.equal(calls.fetches.length, 0, 'nothing is sent');
    }
});

test('upload sends the bundle with PUT and the bundle content type, and returns the status and the answer', async () => {
    const { env, calls } = fakeBrowser({ withExif: true });
    const script = create(env);
    await script.prepare('photo-input');

    const answer = await script.upload('1', '/api/v1/recipes/7/photos/dish');

    assert.equal(answer, '200\t{"name":"abc"}');
    const { url, options } = calls.fetches[0];
    assert.equal(url, '/api/v1/recipes/7/photos/dish');
    assert.equal(options.method, 'PUT');
    assert.equal(options.headers['Content-Type'], BUNDLE_TYPE);
    assert.equal(options.credentials, 'same-origin');
    const length = new DataView(options.body.buffer).getUint32(0, false);
    const large = options.body.subarray(4, 4 + length);
    const small = options.body.subarray(4 + length);
    for (const version of [large, small]) {
        assert.equal(hasMarker(version, 0xE1), false, 'no Exif');
        assert.equal(hasMarker(version, 0xE0), true, 'JFIF stays');
    }
    assert.ok(large.length <= LARGE_BYTES && small.length <= SMALL_BYTES);
});

test('upload answers with the status of the server, and 0 without an answer or without a prepared photo', async () => {
    const { env } = fakeBrowser();
    const script = create(env);
    await script.prepare('photo-input');

    env.status = 429;
    assert.equal(await script.upload('1', '/x'), '429\t');
    env.fetchFails = true;
    assert.equal(await script.upload('1', '/x'), '0\t');
    assert.equal(await script.upload('99', '/x'), '', 'an unknown photo is not a missing answer from the server');
});

test('release frees the preview and the photo', async () => {
    const { env, calls } = fakeBrowser();
    const script = create(env);
    await script.prepare('photo-input');

    script.release('1');
    script.release('1');
    script.release('unknown');

    assert.deepEqual(calls.revoked, ['blob:fake/1']);
    assert.equal(await script.upload('1', '/x'), '');
});

// The one object store the kept photos use, with values by key.
function fakePendingDb() {
    const data = new Map();
    const later = callback => setTimeout(callback, 0);
    const request = work => ({ result: work() });
    const db = {
        createObjectStore: () => {},
        transaction: () => {
            const transaction = {
                objectStore: () => ({
                    get: key => request(() => data.get(key)),
                    put: (value, key) => request(() => { data.set(key, value); }),
                    delete: key => request(() => { data.delete(key); }),
                    clear: () => request(() => { data.clear(); }),
                }),
            };
            later(() => transaction.oncomplete());
            return transaction;
        },
        close: () => {},
    };
    return {
        data,
        open: () => {
            const open = { result: db };
            later(() => open.onsuccess());
            return open;
        },
    };
}

test('keep stores a prepared photo, restore gives it back with a preview, and discard deletes it', async () => {
    const { env } = fakeBrowser();
    env.indexedDB = fakePendingDb();
    const script = create(env);
    await script.prepare('photo-input');

    assert.equal(await script.keep('1', 'a'), true);
    assert.equal(await script.keep('unknown', 'b'), false);
    const [handle, url] = (await create(env).restore('a')).split('\t');
    await script.keep('1', 'c');
    await script.discard('a');

    assert.equal(handle, '1');
    assert.match(url, /^blob:fake\//);
    assert.deepEqual([...env.indexedDB.data.keys()], ['c']);
    assert.equal(await script.restore('a'), '');
    await script.discard('');
    assert.equal(env.indexedDB.data.size, 0);
});

test('a browser that refuses the database keeps nothing, and a read rejects instead of answering with no photo', async () => {
    const { env } = fakeBrowser();
    env.indexedDB = { open: () => { throw new Error('refused'); } };
    const script = create(env);
    await script.prepare('photo-input');

    assert.equal(await script.keep('1', 'a'), false);
    await assert.rejects(script.restore('a'), /refused/);
    await script.discard('a');
});

// Splits the body of an import: each photo is its length as four bytes (big-endian), then its bytes.
function unpack(body) {
    const photos = [];
    const view = new DataView(body.buffer, body.byteOffset, body.byteLength);
    for (let position = 0; position < body.length;) {
        const length = view.getUint32(position, false);
        photos.push(body.subarray(position + 4, position + 4 + length));
        position += 4 + length;
    }
    return photos;
}

test('addImportPhotos keeps the picked files up to the room left, each with a handle and a preview, and clears the input', async () => {
    const { env, calls, input } = fakeBrowser({ files: ['a', 'b'] });

    const reply = await create(env).addImportPhotos('photo-input', 3);

    const [status, ...lines] = reply.split('\n');
    assert.equal(status, 'ok');
    assert.deepEqual(lines.map(line => line.split('\t')[0]), ['1', '2']);
    assert.deepEqual(lines.map(line => line.split('\t')[1]), ['blob:fake/1', 'blob:fake/2']);
    assert.equal(input.value, '', 'the input is cleared, so the same file can be picked again');
    assert.equal(calls.created.length, 2, 'one preview per kept file');
});

test('addImportPhotos answers "over" when the pick holds more files than the room left, and keeps the first ones', async () => {
    const { env } = fakeBrowser({ files: ['a', 'b', 'c'] });
    const script = create(env);

    const reply = await script.addImportPhotos('photo-input', 2);

    const [status, ...lines] = reply.split('\n');
    assert.equal(status, 'over');
    assert.equal(lines.length, 2, 'the first two files are kept');
    // No room left: a new pick keeps nothing and still says "over".
    const full = await script.addImportPhotos('photo-input', 0);
    assert.deepEqual(full.split('\n'), ['over']);
});

test('addImportPhotos answers "ok" with no line for no file or another input', async () => {
    assert.equal(await create(fakeBrowser({ files: [] }).env).addImportPhotos('photo-input', 3), 'ok');
    assert.equal(await create(fakeBrowser().env).addImportPhotos('another-input', 3), 'ok');
});

test('removeImportPhoto frees the preview and the page, and an unknown handle does nothing', async () => {
    const { env, calls } = fakeBrowser({ files: ['a'] });
    const script = create(env);
    await script.addImportPhotos('photo-input', 3);

    script.removeImportPhoto('1');
    script.removeImportPhoto('1');
    script.removeImportPhoto('unknown');

    assert.deepEqual(calls.revoked, ['blob:fake/1']);
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '!', 'the removed page is gone');
});

test('sendImportPhotos shrinks the kept pages under the cap for their number and POSTs them in order, with the language header', async () => {
    const sizes = quality => Math.round(quality * 800 * 1024);
    const { env, calls } = fakeBrowser({ files: [{ width: 2400, height: 1200 }, { width: 1200, height: 600 }], sizes, withExif: true });
    env.status = 202;
    const script = create(env);
    await script.addImportPhotos('photo-input', 3);

    const answer = await script.sendImportPhotos('/api/v1/import/photo', 'nl', '1,2');

    assert.equal(answer, '202\t\t{"name":"abc"}');
    const { url, options } = calls.fetches[0];
    assert.equal(url, '/api/v1/import/photo');
    assert.equal(options.method, 'POST');
    assert.equal(options.headers['Content-Type'], IMPORT_TYPE);
    assert.equal(options.headers['X-RSipe-Language'], 'nl');
    assert.equal(options.credentials, 'same-origin');
    const photos = unpack(options.body);
    assert.equal(photos.length, 2);
    assert.ok(photos.every(photo => photo.length <= 480 * 1024), 'each photo is at most 480 KiB for two pages');
    assert.ok(options.body.length <= 1024 * 1024, 'the body is under the 1 MiB request limit');
    assert.equal(hasMarker(photos[0], 0xE1), false, 'no Exif');
    // The order of the handles is the page order: the first page is the large picture, the second the small one.
    assert.deepEqual(calls.canvases.map(canvas => [canvas.width, canvas.height]), [[1600, 800], [1200, 600]]);
});

for (const [count, cap] of [[1, 800], [2, 480], [3, 320]]) {
    test(`sendImportPhotos with ${count} photo(s) keeps each under ${cap} KiB, so the whole body is under 1 MiB`, async () => {
        // At the best quality each photo is 680 KiB and it shrinks with the quality, so only a smaller cap needs a lower one.
        const sizes = quality => Math.round(quality * 800 * 1024);
        const { env, calls } = fakeBrowser({ files: ['a', 'b', 'c'].slice(0, count), sizes });
        env.status = 202;
        const script = create(env);
        await script.addImportPhotos('photo-input', 3);
        const handles = Array.from({ length: count }, (_, index) => String(index + 1)).join(',');

        await script.sendImportPhotos('/x', null, handles);

        const photos = unpack(calls.fetches[0].options.body);
        assert.equal(photos.length, count);
        assert.ok(photos.every(photo => photo.length <= cap * 1024), `each photo is at most ${cap} KiB`);
        assert.ok(calls.fetches[0].options.body.length <= 1024 * 1024, 'the body is under the 1 MiB request limit');
    });
}

test('sendImportPhotos sends no language header for the automatic choice', async () => {
    const { env, calls } = fakeBrowser({ files: ['a'] });
    env.status = 202;
    const script = create(env);
    await script.addImportPhotos('photo-input', 3);

    await script.sendImportPhotos('/x', null, '1');

    assert.equal('X-RSipe-Language' in calls.fetches[0].options.headers, false);
});

test('sendImportPhotos answers "!" for an unreadable file or an unknown handle, and sends nothing', async () => {
    const unknown = fakeBrowser({ files: ['a'] });
    assert.equal(await create(unknown.env).sendImportPhotos('/x', null, '99'), '!');

    const broken = fakeBrowser({ files: ['a'], decodeFails: true });
    const brokenScript = create(broken.env);
    await brokenScript.addImportPhotos('photo-input', 3);
    assert.equal(await brokenScript.sendImportPhotos('/x', null, '1'), '!');
    assert.equal(unknown.calls.fetches.length + broken.calls.fetches.length, 0);
});

test('sendImportPhotos answers the status and the Retry-After text, and reads the body for 202 and 400 only', async () => {
    const { env } = fakeBrowser({ files: ['a'] });
    const script = create(env);
    await script.addImportPhotos('photo-input', 3);

    env.status = 200;
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '200\t\t');
    env.status = 400;
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '400\t\t{"name":"abc"}');
    env.status = 429;
    env.retryAfter = '3600';
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '429\t3600\t');
    env.fetchFails = true;
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '0\t\t');
});

test('sendImportPhotos keeps the pages after a failed send, so a retry needs no new pick', async () => {
    const { env, calls } = fakeBrowser({ files: ['a'] });
    const script = create(env);
    await script.addImportPhotos('photo-input', 3);

    env.status = 500;
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '500\t\t');
    env.status = 202;
    assert.equal(await script.sendImportPhotos('/x', null, '1'), '202\t\t{"name":"abc"}');
    assert.equal(calls.fetches.length, 2);
});

test('packPhotos joins the photos with their lengths, as RSipe.Lib ImportPhotos reads them', () => {
    const body = packPhotos([Uint8Array.of(1, 2, 3), Uint8Array.of(9)]);

    assert.deepEqual([...body], [0, 0, 0, 3, 1, 2, 3, 0, 0, 0, 1, 9]);
});

test('each prepared photo has its own handle', async () => {
    const { env } = fakeBrowser();
    const script = create(env);

    const first = (await script.prepare('photo-input')).split('\t')[0];
    const second = (await script.prepare('photo-input')).split('\t')[0];

    assert.notEqual(first, second);
});
