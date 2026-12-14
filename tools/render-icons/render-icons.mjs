// Draws the app icons of RSipe from logo.svg, in the installed Google Chrome:
//   cd tools/render-icons
//   npm ci
//   node render-icons.mjs [--svg <logo.svg>] [--out <folder>]
//
// It writes rsipe-logo-192.png, rsipe-logo-512.png and rsipe-logo-maskable-512.png into
// src/RSipe.Client/wwwroot/icons/ (or --out). The logo is a square SVG that fills the whole icon
// with its background colour. Android may cut the maskable icon to a circle of 80% of its width,
// so the script fails when anything but the background lies outside that circle (check-maskable.mjs).
//
// Chrome on Android doesn't download an icon again while its URL stays the same. A new logo
// therefore needs new file names: change ICONS below, then the manifest and the pages that link them.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { findOutsidePixel } from './check-maskable.mjs';

const here = path.dirname(fileURLToPath(import.meta.url));
const ICONS = [
    { file: 'rsipe-logo-192.png', size: 192 },
    { file: 'rsipe-logo-512.png', size: 512 },
    { file: 'rsipe-logo-maskable-512.png', size: 512, maskable: true },
];

class RenderError extends Error {}

function readArguments(args) {
    const options = {
        svg: path.join(here, 'logo.svg'),
        out: path.join(here, '..', '..', 'src', 'RSipe.Client', 'wwwroot', 'icons'),
    };
    for (let i = 0; i < args.length; i += 2) {
        const name = args[i];
        if ((name !== '--svg' && name !== '--out') || !args[i + 1]) {
            throw new RenderError(`Unknown or incomplete argument '${name}'. Usage: node render-icons.mjs [--svg <logo.svg>] [--out <folder>]`);
        }
        options[name.slice(2)] = path.resolve(args[i + 1]);
    }
    return options;
}

// Chrome, like Edge, tests for an empty Windows password with a real sign-in at the start of every
// new profile, which logs a failed sign-in (event 4625). This profile starts with the answer already
// stored (see 20261209-launch-edge.mjs in the project notes). Other systems ignore the file.
function profileWithPasswordAnswer() {
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'render-icons-'));
    const chromeTime = (BigInt(Date.now()) * 1000n + 11644473600000000n).toString();
    const state = { password_manager: { os_password_blank: false, os_password_last_changed: chromeTime } };
    fs.writeFileSync(path.join(profile, 'Local State'), JSON.stringify(state));
    return profile;
}

async function startChrome(profile) {
    try {
        return await chromium.launchPersistentContext(profile, { channel: 'chrome', viewport: { width: 512, height: 512 }, deviceScaleFactor: 1 });
    } catch (error) {
        throw new RenderError(`Could not start Google Chrome (${String(error.message).split('\n')[0]}). Install it with: winget install --id Google.Chrome --exact`);
    }
}

// Draws the SVG at size x size and returns the PNG. A scale below 1 draws the logo smaller around
// the middle, on `background` (a CSS colour).
async function draw(page, svg, size, scale = 1, background = 'transparent') {
    const source = `data:image/svg+xml;base64,${Buffer.from(svg).toString('base64')}`;
    await page.setViewportSize({ width: size, height: size });
    await page.setContent(`<!DOCTYPE html><body style="margin:0;background:${background}"><img id="logo" src="${source}" width="${size}" height="${size}" style="display:block;transform:scale(${scale})">`);
    await page.waitForFunction(() => document.getElementById('logo').complete);
    if (!(await page.evaluate(() => document.getElementById('logo').naturalWidth))) {
        throw new RenderError('Chrome could not draw the SVG. Fix: open it in Chrome and check that it is valid SVG with a viewBox.');
    }
    return page.screenshot({ type: 'png', clip: { x: 0, y: 0, width: size, height: size } });
}

// The RGBA pixels of a PNG, decoded by the page.
async function pixelsOf(page, png) {
    const values = await page.evaluate(async (base64) => {
        const image = new Image();
        image.src = `data:image/png;base64,${base64}`;
        await image.decode();
        const canvas = new OffscreenCanvas(image.naturalWidth, image.naturalHeight);
        const context = canvas.getContext('2d');
        context.drawImage(image, 0, 0);
        return Array.from(context.getImageData(0, 0, canvas.width, canvas.height).data);
    }, png.toString('base64'));
    return Uint8ClampedArray.from(values);
}

// The maskable icon: the logo as drawn when it fits the safe zone. When it only touches the edge of
// the zone (the R's stem corners sit right on it, and anti-aliasing then paints a pixel outside),
// the logo is drawn 2% smaller on its own background colour. A logo that is still outside fails.
const MASKABLE_SCALES = [1, 0.98];

async function drawMaskable(page, svg, size, svgPath) {
    let firstOutside;
    let background = 'transparent';
    for (const scale of MASKABLE_SCALES) {
        const png = await draw(page, svg, size, scale, background);
        const pixels = await pixelsOf(page, png);
        const outside = findOutsidePixel(pixels, size);
        if (!outside) {
            if (scale !== 1) console.log(`The logo touches the edge of the maskable safe zone, so the maskable icon draws it at ${scale * 100}%.`);
            return png;
        }
        firstOutside ??= outside;
        const [r, g, b, a] = pixels;
        background = `rgba(${r},${g},${b},${a / 255})`;
    }
    throw new RenderError(`The logo draws outside the maskable safe zone (the central 80% circle): pixel (${firstOutside.x}, ${firstOutside.y}) is not the background. Fix: make the shape smaller or move it towards the middle in ${svgPath}.`);
}

async function main() {
    const { svg: svgPath, out } = readArguments(process.argv.slice(2));
    if (!fs.existsSync(svgPath)) {
        throw new RenderError(`The logo ${svgPath} is missing. Fix: put the logo SVG there, or pass --svg <file>.`);
    }
    if (!fs.existsSync(out)) {
        throw new RenderError(`The output folder ${out} is missing. Fix: create it, or pass --out <folder>.`);
    }
    const svg = fs.readFileSync(svgPath);
    const profile = profileWithPasswordAnswer();
    const context = await startChrome(profile);
    try {
        const page = await context.newPage();
        const rendered = [];
        for (const icon of ICONS) {
            const png = icon.maskable ? await drawMaskable(page, svg, icon.size, svgPath) : await draw(page, svg, icon.size);
            rendered.push({ ...icon, png });
        }
        for (const icon of rendered) {
            fs.writeFileSync(path.join(out, icon.file), icon.png);
            console.log(`wrote ${path.join(out, icon.file)} (${icon.size} x ${icon.size}, ${icon.png.length} bytes)`);
        }
    } finally {
        await context.close();
        fs.rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
    }
}

main().catch((error) => {
    console.error(error instanceof RenderError ? `render-icons: ${error.message}` : error);
    process.exit(1);
});
