// Tests check-maskable.mjs, and render-icons.mjs on a logo that breaks the rule. Run it in this
// folder, after npm ci, on a PC with Google Chrome: node --test
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import { findOutsidePixel } from './check-maskable.mjs';

const SIZE = 10;

// A SIZE x SIZE image in one colour, with the given pixels set to another colour.
function image(dark = []) {
    const pixels = new Uint8ClampedArray(SIZE * SIZE * 4);
    for (let i = 0; i < SIZE * SIZE; i++) pixels.set([245, 197, 24, 255], i * 4);
    for (const [x, y] of dark) pixels.set([22, 22, 22, 255], (y * SIZE + x) * 4);
    return pixels;
}

test('an image of one colour has nothing outside the circle', () => {
    assert.equal(findOutsidePixel(image(), SIZE), null);
});

test('a mark in the middle is inside the circle', () => {
    assert.equal(findOutsidePixel(image([[4, 4], [5, 5], [3, 5]]), SIZE), null);
});

test('a mark near a corner is outside the circle, and the answer names the pixel', () => {
    assert.deepEqual(findOutsidePixel(image([[1, 0]]), SIZE), { x: 1, y: 0 });
});

test('a pixel that is only a little off the background colour counts, as anti-aliasing leaves it', () => {
    const pixels = image();
    pixels.set([245, 197, 23, 255], 9 * 4);
    assert.deepEqual(findOutsidePixel(pixels, SIZE), { x: 9, y: 0 });
});

test('the script fails, and names the pixel, for a logo with a shape outside the maskable zone', () => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'render-icons-test-'));
    try {
        const svg = path.join(folder, 'bad.svg');
        fs.writeFileSync(svg, '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512"><rect width="512" height="512" fill="#F5C518"/><rect x="20" y="20" width="60" height="60" fill="#161616"/></svg>');
        const script = path.join(path.dirname(fileURLToPath(import.meta.url)), 'render-icons.mjs');
        const run = spawnSync(process.execPath, [script, '--svg', svg, '--out', folder], { encoding: 'utf8' });
        assert.notEqual(run.status, 0);
        assert.match(run.stderr, /outside the maskable safe zone/);
        assert.match(run.stderr, /pixel \(20, 20\)/);
        assert.equal(fs.existsSync(path.join(folder, 'rsipe-logo-maskable-512.png')), false);
    } finally {
        fs.rmSync(folder, { recursive: true, force: true });
    }
});
