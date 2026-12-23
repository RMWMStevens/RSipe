// Tests src/RSipe.Client/wwwroot/js/barcode.js, the browser side of the barcode scan: the code that leaves it,
// the choice of reader, the camera states and the stop. It runs the real file with fakes for the browser. The
// last tests run the real ZXing reader that the app serves from /scanner (src/RSipe.App/wwwroot/scanner) on
// drawn barcodes; the camera and the browser's own detector are checked on a phone (docs/features/barcode-scan.md).
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/barcode.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const barcode = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);
const { SCANNER_MODULE, codeOf, create, expandUpcE, locateFile } = barcode;

const scannerFolder = new URL('../../src/RSipe.App/wwwroot/scanner/', import.meta.url);

test('locateFile points every ZXing file at the scanner folder, never at a CDN', () => {
    assert.equal(locateFile('zxing_reader.wasm'), '/scanner/zxing_reader.wasm');
    assert.equal(locateFile('reader/zxing_reader.wasm'), '/scanner/zxing_reader.wasm');
    assert.equal(locateFile('https://cdn.example/x/zxing_reader.wasm'), '/scanner/zxing_reader.wasm');
    assert.equal(SCANNER_MODULE, '/scanner/es/reader/index.js');
});

test('the scanner files exist, and the reader module does not name another site', () => {
    for (const file of ['es/reader/index.js', 'es/share.js', 'zxing_reader.wasm', 'NOTICE.txt', 'LICENSE-zxing-wasm.txt']) {
        assert.ok(fs.existsSync(new URL(file, scannerFolder)), file);
    }
    assert.match(fs.readFileSync(new URL('es/reader/index.js', scannerFolder), 'utf8'), /from "\.\.\/share\.js"/);
});

test('expandUpcE gives the UPC-A of a known UPC-E, and null for what is not one', () => {
    assert.equal(expandUpcE('04252614'), '042100005264');
    assert.equal(expandUpcE('21234565'), null);
    assert.equal(expandUpcE('1234'), null);
    assert.equal(expandUpcE('0123456a'), null);
});

test('expandUpcE keeps the check digit and the number system, and puts the zeros by the last digit', () => {
    // Last digit 0, 1 or 2: d1 d2 d6, 0000, d3 d4 d5.
    assert.equal(expandUpcE('01234500').slice(0, 11), '0' + '12' + '0' + '0000' + '345');
    assert.equal(expandUpcE('11234522').slice(0, 11), '1' + '12' + '2' + '0000' + '345');
    // 3: d1 d2 d3, 00000, d4 d5. 4: d1 d2 d3 d4, 00000, d5. 5 to 9: d1 to d5, 0000, d6.
    assert.equal(expandUpcE('01234530').slice(0, 11), '0' + '123' + '00000' + '45');
    assert.equal(expandUpcE('01234540').slice(0, 11), '0' + '1234' + '00000' + '5');
    assert.equal(expandUpcE('01234565').slice(0, 11), '0' + '12345' + '0000' + '6');
    assert.equal(expandUpcE('01234565')?.at(-1), '5');
});

test('codeOf gives digits for a product code, expands a UPC-E, and drops everything else', () => {
    assert.equal(codeOf('5412345678908', 'EAN-13'), '5412345678908');
    assert.equal(codeOf(' 5412345678908 ', 'ean_13'), '5412345678908');
    assert.equal(codeOf('036000291452', 'UPC-A'), '036000291452');
    assert.equal(codeOf('24252615', 'EAN-8'), '24252615');
    assert.equal(codeOf('04252614', 'UPC-E'), expandUpcE('04252614'));
    assert.equal(codeOf('04252614', 'upc_e'), expandUpcE('04252614'));
    assert.equal(codeOf('https://example.com', 'QRCode'), '');
    assert.equal(codeOf('12345', 'EAN-13'), '');
    assert.equal(codeOf('', 'EAN-13'), '');
    assert.equal(codeOf(undefined, undefined), '');
    assert.equal(codeOf('1234567890123456', 'ITF'), '');
});

// A fake browser: a video that is ready at once, a camera that gives a stream or fails with a named error, and timers that run now.
function fakeBrowser({ online = true, mediaDevices, BarcodeDetector, zxing, importMissing = false } = {}) {
    const calls = { imports: [], tracksStopped: 0, played: 0, prepared: [] };
    const track = { stop: () => { calls.tracksStopped++; } };
    const stream = { getTracks: () => [track] };
    const video = {
        readyState: 4,
        videoWidth: 1280,
        videoHeight: 720,
        srcObject: null,
        muted: false,
        attributes: {},
        setAttribute(name, value) { this.attributes[name] = value; },
        play: async () => { calls.played++; },
    };
    const queue = [];
    const env = {
        navigator: { onLine: online, mediaDevices: mediaDevices === undefined ? { getUserMedia: async () => stream } : mediaDevices },
        document: {
            getElementById: id => (id === 'scan-video' ? video : null),
            createElement: () => ({
                width: 0,
                height: 0,
                getContext: () => ({ drawImage() {}, getImageData: (x, y, width, height) => ({ width, height, data: new Uint8ClampedArray(4) }) }),
            }),
        },
        BarcodeDetector,
        importModule: async path => {
            calls.imports.push(path);
            if (importMissing) {
                throw new Error('404');
            }
            return zxing;
        },
        setTimeout: callback => { queue.push(callback); return queue.length; },
        clearTimeout: () => {},
    };
    // Runs the timers until none is left, at most a few rounds.
    async function runTimers(rounds = 20) {
        for (let round = 0; round < rounds && queue.length > 0; round++) {
            await queue.shift()();
        }
    }
    return { env, calls, video, stream, runTimers, queue };
}

function fakeZxing(results) {
    const calls = { reads: 0, options: null, overrides: null };
    const queue = [...results];
    return {
        calls,
        prepareZXingModule: async options => { calls.overrides = options.overrides; },
        readBarcodes: async (image, options) => { calls.reads++; calls.options = options; return queue.length > 0 ? queue.shift() : []; },
    };
}

test('start without a connection says offline and loads and asks for nothing', async () => {
    const browser = fakeBrowser({ online: false });
    const scanner = create(browser.env);

    assert.equal(await scanner.start('scan-video'), 'offline');
    assert.deepEqual(browser.calls.imports, []);
    assert.equal(browser.video.srcObject, null);
});

test('stop while the camera permission is pending frees the camera that arrives and start says stopped', async () => {
    let allow;
    const pending = new Promise(resolve => { allow = resolve; });
    const browser = fakeBrowser({ zxing: fakeZxing([]), mediaDevices: { getUserMedia: () => pending } });
    const scanner = create(browser.env);

    const started = scanner.start('scan-video');
    await new Promise(resolve => setImmediate(resolve));
    scanner.stop();
    allow(browser.stream);

    assert.equal(await started, 'stopped');
    assert.equal(browser.calls.tracksStopped, 1);
    assert.equal(browser.video.srcObject, null);
    assert.equal(await scanner.next(), '');
});

test('stop while the reader loads stops the start before the camera is asked for', async () => {
    let load;
    const zxing = fakeZxing([]);
    const browser = fakeBrowser({ zxing });
    browser.env.importModule = () => new Promise(resolve => { load = () => resolve(zxing); });
    let asked = 0;
    browser.env.navigator.mediaDevices = { getUserMedia: async () => { asked++; return browser.stream; } };
    const scanner = create(browser.env);

    const started = scanner.start('scan-video');
    await new Promise(resolve => setImmediate(resolve));
    scanner.stop();
    load();

    assert.equal(await started, 'stopped');
    assert.equal(asked, 0);
    assert.equal(await scanner.next(), '');
});

test('stop while the video starts to play frees the camera, also when play fails', async () => {
    for (const fails of [false, true]) {
        const browser = fakeBrowser({ zxing: fakeZxing([]) });
        let finish;
        browser.video.play = () => new Promise((resolve, reject) => { finish = fails ? () => reject(new Error('aborted')) : resolve; });
        const scanner = create(browser.env);

        const started = scanner.start('scan-video');
        await new Promise(resolve => setImmediate(resolve));
        scanner.stop();
        finish();

        assert.equal(await started, 'stopped', `play ${fails ? 'fails' : 'resolves'}`);
        assert.equal(browser.calls.tracksStopped, 1);
        assert.equal(await scanner.next(), '');
    }
});

test('a second start while the first waits for the camera supersedes it: the first says stopped, the second runs', async () => {
    const browser = fakeBrowser({ zxing: fakeZxing([]) });
    const allows = [];
    browser.env.navigator.mediaDevices = { getUserMedia: () => new Promise(resolve => { allows.push(() => resolve(browser.stream)); }) };
    const scanner = create(browser.env);

    const first = scanner.start('scan-video');
    await new Promise(resolve => setImmediate(resolve));
    const second = scanner.start('scan-video');
    await new Promise(resolve => setImmediate(resolve));
    allows.forEach(allow => allow());

    assert.equal(await first, 'stopped');
    assert.equal(await second, 'ok');
    assert.equal(browser.video.srcObject, browser.stream);
    assert.equal(browser.calls.tracksStopped, 1);
});

test('start without the camera API (a page that is not secure) says insecure', async () => {
    const browser = fakeBrowser({ mediaDevices: undefined });
    browser.env.navigator.mediaDevices = undefined;

    assert.equal(await create(browser.env).start('scan-video'), 'insecure');
});

test('without BarcodeDetector, ZXing loads from the scanner folder with its files located there, then the camera starts', async () => {
    const zxing = fakeZxing([]);
    const browser = fakeBrowser({ zxing });
    const scanner = create(browser.env);

    assert.equal(await scanner.start('scan-video'), 'ok');

    assert.deepEqual(browser.calls.imports, ['/scanner/es/reader/index.js']);
    assert.equal(zxing.calls.overrides.locateFile('zxing_reader.wasm'), '/scanner/zxing_reader.wasm');
    assert.equal(browser.video.srcObject, browser.stream);
    assert.equal(browser.video.attributes.playsinline, '');
    assert.equal(browser.video.muted, true);
    assert.equal(browser.calls.played, 1);
    scanner.stop();
});

test('with BarcodeDetector, nothing is loaded and the browser reads the code', async () => {
    class Detector {
        static async getSupportedFormats() { return ['ean_13', 'ean_8', 'upc_a', 'upc_e', 'qr_code']; }
        constructor(options) { Detector.options = options; }
        async detect() { return [{ rawValue: '5412345678908', format: 'ean_13' }]; }
    }
    const browser = fakeBrowser({ BarcodeDetector: Detector });
    const scanner = create(browser.env);

    assert.equal(await scanner.start('scan-video'), 'ok');
    const code = scanner.next();
    await browser.runTimers();

    assert.equal(await code, '5412345678908');
    assert.deepEqual(browser.calls.imports, []);
    assert.deepEqual(Detector.options.formats, ['ean_13', 'ean_8', 'upc_a', 'upc_e']);
});

test('a BarcodeDetector without EAN-13 is not used: ZXing is', async () => {
    class Detector {
        static async getSupportedFormats() { return ['qr_code']; }
    }
    const browser = fakeBrowser({ BarcodeDetector: Detector, zxing: fakeZxing([]) });

    assert.equal(await create(browser.env).start('scan-video'), 'ok');
    assert.equal(browser.calls.imports.length, 1);
});

test('ZXing reads the picture and an invalid or empty read is skipped until a valid code comes', async () => {
    const zxing = fakeZxing([
        [],
        [{ text: '5412345678901', format: 'EAN-13', isValid: false }],
        [{ text: 'https://example.com', format: 'QRCode', isValid: true }],
        [{ text: '04252614', format: 'UPC-E', isValid: true }],
    ]);
    const browser = fakeBrowser({ zxing });
    const scanner = create(browser.env);
    await scanner.start('scan-video');

    const code = scanner.next();
    await browser.runTimers();

    assert.equal(await code, expandUpcE('04252614'));
    assert.equal(zxing.calls.reads, 4);
    assert.deepEqual(zxing.calls.options.formats, ['EAN-13', 'EAN-8', 'UPC-A', 'UPC-E']);
});

test('a read that throws is skipped, and the next picture is tried', async () => {
    const zxing = fakeZxing([]);
    let calls = 0;
    zxing.readBarcodes = async () => {
        calls++;
        if (calls === 1) {
            throw new Error('bad picture');
        }
        return [{ text: '24252615', format: 'EAN-8', isValid: true }];
    };
    const browser = fakeBrowser({ zxing });
    const scanner = create(browser.env);
    await scanner.start('scan-video');

    const code = scanner.next();
    await browser.runTimers();

    assert.equal(await code, '24252615');
});

test('stop frees the camera and the video, ends a wait with an empty code, and ends the looking', async () => {
    const zxing = fakeZxing([]);
    const browser = fakeBrowser({ zxing });
    const scanner = create(browser.env);
    await scanner.start('scan-video');
    const code = scanner.next();

    scanner.stop();

    assert.equal(await code, '');
    assert.equal(browser.calls.tracksStopped, 1);
    assert.equal(browser.video.srcObject, null);
    await browser.runTimers();
    assert.equal(zxing.calls.reads, 0);
    assert.equal(await scanner.next(), '');
});

test('start names why the camera did not start, and frees nothing it did not take', async () => {
    const cases = {
        NotAllowedError: 'denied',
        SecurityError: 'denied',
        NotFoundError: 'none',
        OverconstrainedError: 'none',
        NotReadableError: 'failed',
        AbortError: 'failed',
    };
    for (const [name, expected] of Object.entries(cases)) {
        const browser = fakeBrowser({
            zxing: fakeZxing([]),
            mediaDevices: { getUserMedia: async () => { throw Object.assign(new Error(name), { name }); } },
        });

        assert.equal(await create(browser.env).start('scan-video'), expected, name);
        assert.equal(browser.calls.tracksStopped, 0);
    }
});

test('start says failed when ZXing can not be loaded while online, and offline when the connection is gone', async () => {
    assert.equal(await create(fakeBrowser({ importMissing: true }).env).start('scan-video'), 'failed');
    assert.equal(await create(fakeBrowser({ online: false, importMissing: true }).env).start('scan-video'), 'offline');
});

test('start twice stops the first run: the camera is freed before it starts again', async () => {
    const browser = fakeBrowser({ zxing: fakeZxing([]) });
    const scanner = create(browser.env);

    await scanner.start('scan-video');
    await scanner.start('scan-video');

    assert.equal(browser.calls.tracksStopped, 1);
    scanner.stop();
    assert.equal(browser.calls.tracksStopped, 2);
});

// ---- The real ZXing reader on drawn barcodes ----

const L = ['0001101', '0011001', '0010011', '0111101', '0100011', '0110001', '0101111', '0111011', '0110111', '0001011'];
const G = ['0100111', '0110011', '0011011', '0100001', '0011101', '0111001', '0000101', '0010001', '0001001', '0010111'];
const R = L.map(code => [...code].map(bit => (bit === '0' ? '1' : '0')).join(''));
const FIRST = ['LLLLLL', 'LLGLGG', 'LLGGLG', 'LLGGGL', 'LGLLGG', 'LGGLLG', 'LGGGLL', 'LGLGLG', 'LGLGGL', 'LGGLGL'];
const UPC_E_PARITY = ['EEEOOO', 'EEOEOO', 'EEOOEO', 'EEOOOE', 'EOEEOO', 'EOOEEO', 'EOOOEE', 'EOEOEO', 'EOEOOE', 'EOOEOE'];

function ean13Modules(digits) {
    const parity = FIRST[Number(digits[0])];
    let modules = '101';
    for (let index = 0; index < 6; index++) {
        const digit = Number(digits[index + 1]);
        modules += parity[index] === 'L' ? L[digit] : G[digit];
    }
    modules += '01010';
    for (let index = 7; index < 13; index++) {
        modules += R[Number(digits[index])];
    }
    return `${modules}101`;
}

function ean8Modules(digits) {
    let modules = '101';
    for (let index = 0; index < 4; index++) {
        modules += L[Number(digits[index])];
    }
    modules += '01010';
    for (let index = 4; index < 8; index++) {
        modules += R[Number(digits[index])];
    }
    return `${modules}101`;
}

function upcEModules(digits) {
    const parity = UPC_E_PARITY[Number(digits[7])];
    let modules = '101';
    for (let index = 0; index < 6; index++) {
        const digit = Number(digits[index + 1]);
        modules += parity[index] === 'O' ? L[digit] : G[digit];
    }
    return `${modules}010101`;
}

// An image of the modules: black bars on white, with a quiet zone, as the ImageData the reader takes.
function imageOf(modules, { scale = 3, height = 90, quiet = 12 } = {}) {
    const width = (modules.length + quiet * 2) * scale;
    const data = new Uint8ClampedArray(width * height * 4).fill(255);
    for (let index = 0; index < modules.length; index++) {
        if (modules[index] !== '1') {
            continue;
        }
        for (let y = 10; y < height - 10; y++) {
            for (let x = 0; x < scale; x++) {
                const at = (y * width + (index + quiet) * scale + x) * 4;
                data[at] = data[at + 1] = data[at + 2] = 0;
            }
        }
    }
    return { data, width, height, colorSpace: 'srgb' };
}

let zxingModule;
async function realZxing() {
    if (!zxingModule) {
        // The URL's href is already encoded; going through .pathname and pathToFileURL encodes it a second
        // time, which breaks the import in a folder with a space in its name (the worktrees under "( local )").
        zxingModule = await import(new URL('es/reader/index.js', scannerFolder).href);
        await zxingModule.prepareZXingModule({
            overrides: { wasmBinary: fs.readFileSync(new URL('zxing_reader.wasm', scannerFolder)).buffer },
            fireImmediately: true,
        });
    }
    return zxingModule;
}

async function readWithZxing(modules) {
    const zxing = await realZxing();
    const results = await zxing.readBarcodes(imageOf(modules), { formats: ['EAN-13', 'EAN-8', 'UPC-A', 'UPC-E'], maxNumberOfSymbols: 1 });
    assert.equal(results.length, 1, 'one code read');
    return codeOf(results[0].text, results[0].format);
}

test('the real ZXing reads an EAN-13 as its 13 digits', async () => {
    assert.equal(await readWithZxing(ean13Modules('5412345678908')), '5412345678908');
});

test('the real ZXing reads a UPC-A in a form the server turns into its 13 digits', async () => {
    const code = await readWithZxing(ean13Modules('0036000291452'));
    assert.ok(code === '036000291452' || code === '0036000291452', code);
});

test('the real ZXing reads an EAN-8', async () => {
    assert.equal(await readWithZxing(ean8Modules('24252614')), '24252614');
});

test('the real ZXing reads a UPC-E, and the code that leaves is its UPC-A (the reader itself gives it as 13 digits)', async () => {
    const code = await readWithZxing(upcEModules('04252614'));
    assert.equal(code.slice(-12), expandUpcE('04252614'));
    assert.ok(code.length === 12 || code === `0${expandUpcE('04252614')}`, code);
});
