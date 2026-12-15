// The browser side of the barcode scan: the camera, and the reading of a code from its pictures. .NET can't
// reach a camera, so this file does. It reads with the browser's own BarcodeDetector when there is one
// (Chrome on Android). Otherwise it loads the ZXing reader from this site's /scanner folder, on the first
// scan only: the files are not in the first download, and nothing is loaded from another site. An ES module
// that .NET imports when the scanner opens, with JSHost.ImportAsync (Scanning/BarcodeScript.cs), so a start
// on another page loads nothing of it. tests/js/barcode.test.mjs tests it, with fakes for the browser.
//
// A code leaves here as digits only: a UPC-E is expanded to its UPC-A first (RSipe.Lib's Barcode does the
// same on the server, which also checks the check digit).

export const SCANNER_FOLDER = '/scanner/';
export const SCANNER_MODULE = `${SCANNER_FOLDER}es/reader/index.js`;

// The ZXing names and the BarcodeDetector names of the formats a product box has.
const ZXING_FORMATS = ['EAN-13', 'EAN-8', 'UPC-A', 'UPC-E'];
const NATIVE_FORMATS = ['ean_13', 'ean_8', 'upc_a', 'upc_e'];

// The picture handed to ZXing is at most this wide: a bigger one reads no better and is slower.
const MAX_WIDTH = 960;
const LOOK_EVERY_MS = 150;

/**
 * Returns the address of a ZXing file in the scanner folder. The package's own default points at a CDN.
 * @param {string} path the name ZXing asks for, such as "zxing_reader.wasm"
 * @returns {string}
 */
export function locateFile(path) {
    return `${SCANNER_FOLDER}${String(path).split('/').pop()}`;
}

/**
 * Returns the 12-digit UPC-A that an 8-digit UPC-E stands for, or null when the number system is not 0 or 1.
 * @param {string} upcE
 * @returns {string | null}
 */
export function expandUpcE(upcE) {
    if (!/^[01]\d{7}$/.test(upcE)) {
        return null;
    }

    const middle = upcE.slice(1, 7);
    const last = middle[5];
    let body;
    if (last === '0' || last === '1' || last === '2') {
        body = `${middle.slice(0, 2)}${last}0000${middle.slice(2, 5)}`;
    } else if (last === '3') {
        body = `${middle.slice(0, 3)}00000${middle.slice(3, 5)}`;
    } else if (last === '4') {
        body = `${middle.slice(0, 4)}00000${middle[4]}`;
    } else {
        body = `${middle.slice(0, 5)}0000${last}`;
    }

    return `${upcE[0]}${body}${upcE[7]}`;
}

/**
 * Returns the digits to send for a read code: the text as it is, a UPC-E expanded, or "" for text that is not a
 * product code. Whether the check digit is right is left to the server.
 * @param {string} text
 * @param {string} format the reader's name for the format
 * @returns {string}
 */
export function codeOf(text, format) {
    const digits = String(text ?? '').trim();
    if (!/^\d+$/.test(digits)) {
        return '';
    }

    const isUpcE = /^upc[-_]?e$/i.test(String(format ?? ''));
    if (isUpcE && digits.length === 8) {
        return expandUpcE(digits) ?? '';
    }

    return digits.length === 8 || digits.length === 12 || digits.length === 13 ? digits : '';
}

/**
 * Makes the scanner on top of an environment, so a test can pass a fake browser.
 * @param {{ navigator: any, document: any, BarcodeDetector: any, importModule: (path: string) => Promise<any>, setTimeout: Function, clearTimeout: Function }} env
 */
export function create(env) {
    let stream = null;
    let video = null;
    let read = null;
    let timer = null;
    let waiting = null;
    let stopped = true;
    // Counts the stops: a start that finds it changed while it waited was stopped, and gives up.
    let generation = 0;

    const online = () => env.navigator.onLine !== false;

    // Returns a function that reads a code from the video's current picture: the browser's own detector, else ZXing.
    async function chooseReader() {
        if (env.BarcodeDetector) {
            try {
                const supported = await env.BarcodeDetector.getSupportedFormats();
                if (supported.includes('ean_13')) {
                    const detector = new env.BarcodeDetector({ formats: NATIVE_FORMATS.filter(format => supported.includes(format)) });
                    return async element => {
                        const found = await detector.detect(element);
                        return found.length > 0 ? { text: found[0].rawValue, format: found[0].format } : null;
                    };
                }
            } catch {
                // The detector is there but not usable: ZXing reads instead.
            }
        }

        if (!online()) {
            throw new Error('offline');
        }

        const zxing = await env.importModule(SCANNER_MODULE);
        await zxing.prepareZXingModule({ overrides: { locateFile }, fireImmediately: true });
        return async element => {
            const width = Math.min(MAX_WIDTH, element.videoWidth || MAX_WIDTH);
            const height = Math.max(1, Math.round(width * (element.videoHeight || 1) / (element.videoWidth || 1)));
            const canvas = env.document.createElement('canvas');
            canvas.width = width;
            canvas.height = height;
            const context = canvas.getContext('2d', { willReadFrequently: true });
            context.drawImage(element, 0, 0, width, height);
            const found = await zxing.readBarcodes(context.getImageData(0, 0, width, height), { formats: ZXING_FORMATS, maxNumberOfSymbols: 1 });
            const hit = found.find(result => result.isValid !== false && result.text);
            return hit ? { text: hit.text, format: hit.format } : null;
        };
    }

    function release() {
        if (timer !== null) {
            env.clearTimeout(timer);
            timer = null;
        }
        if (stream) {
            for (const track of stream.getTracks()) {
                track.stop();
            }
            stream = null;
        }
        if (video) {
            video.srcObject = null;
            video = null;
        }
        read = null;
    }

    function finish(code) {
        const resolve = waiting;
        waiting = null;
        if (resolve) {
            resolve(code);
        }
    }

    async function look() {
        timer = null;
        if (stopped || !read || !video) {
            return;
        }

        try {
            if (video.readyState >= 2) {
                const hit = await read(video);
                const code = hit ? codeOf(hit.text, hit.format) : '';
                if (code && !stopped) {
                    finish(code);
                    return;
                }
            }
        } catch {
            // One picture that can't be read is skipped: the next one may do.
        }

        if (!stopped) {
            timer = env.setTimeout(look, LOOK_EVERY_MS);
        }
    }

    return {
        /**
         * Starts the camera in the video element with this id and gets the reader ready. Returns "ok", or why not:
         * "offline", "insecure" (no camera API), "denied" (no permission), "none" (no camera), "stopped" (stop came first) or "failed".
         * @param {string} videoId
         * @returns {Promise<string>}
         */
        async start(videoId) {
            stop();
            const mine = generation;
            if (!online()) {
                return 'offline';
            }

            const devices = env.navigator.mediaDevices;
            if (!devices?.getUserMedia) {
                return 'insecure';
            }

            let reader;
            try {
                reader = await chooseReader();
            } catch (error) {
                return generation !== mine ? 'stopped' : error?.message === 'offline' ? 'offline' : 'failed';
            }

            if (generation !== mine) {
                return 'stopped';
            }

            read = reader;
            const element = env.document.getElementById(videoId);
            if (!element) {
                return 'failed';
            }

            let opened;
            try {
                opened = await devices.getUserMedia({ video: { facingMode: { ideal: 'environment' } }, audio: false });
            } catch (error) {
                const name = error?.name ?? '';
                return generation !== mine ? 'stopped'
                    : name === 'NotAllowedError' || name === 'SecurityError' ? 'denied'
                        : name === 'NotFoundError' || name === 'OverconstrainedError' ? 'none'
                            : 'failed';
            }

            if (generation !== mine) {
                opened.getTracks().forEach(track => track.stop());
                return 'stopped';
            }

            stream = opened;
            video = element;
            video.srcObject = stream;
            video.setAttribute('playsinline', '');
            video.muted = true;
            try {
                await video.play();
            } catch {
                if (generation !== mine) {
                    return 'stopped';
                }

                release();
                return 'failed';
            }

            if (generation !== mine) {
                return 'stopped';
            }

            stopped = false;
            return 'ok';
        },

        /**
         * Waits for the next code in front of the camera. Returns its digits, or "" when the scanner was stopped first.
         * @returns {Promise<string>}
         */
        next() {
            if (stopped || !read) {
                return Promise.resolve('');
            }

            finish('');
            return new Promise(resolve => {
                waiting = resolve;
                if (timer === null) {
                    timer = env.setTimeout(look, 0);
                }
            });
        },

        stop,
    };

    function stop() {
        generation++;
        stopped = true;
        release();
        finish('');
    }
}

const scanner = create({
    get navigator() { return globalThis.navigator; },
    get document() { return globalThis.document; },
    get BarcodeDetector() { return globalThis.BarcodeDetector; },
    importModule: path => import(path),
    setTimeout: (callback, milliseconds) => globalThis.setTimeout(callback, milliseconds),
    clearTimeout: id => globalThis.clearTimeout(id),
});

export const { start, next, stop } = scanner;
