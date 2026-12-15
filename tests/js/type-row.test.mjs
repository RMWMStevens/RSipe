// Tests src/RSipe.Client/wwwroot/js/type-row.js, the browser side of the recipe type buttons: how many
// types fit on the first line next to "…". It runs the real file with fakes for the browser. Needs
// only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/type-row.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const { create, fitCount, scaleOf } = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);

// Nine chips as wide as the English ones are on a phone (measured widths plus the check mark's room).
const widths = [86, 80, 100, 78, 90, 96, 70, 82, 88];

test('fitCount: all chips fit without "…" on a wide line', () => {
    assert.equal(fitCount(widths, 44, 1000, 8), 9);
});

test('fitCount: as many as fit next to "…" on a narrow line', () => {
    // 44 + 8 + 86 + 8 + 80 = 226; the third chip (100) needs 334.
    assert.equal(fitCount(widths, 44, 328, 8), 2);
    assert.equal(fitCount(widths, 44, 334.5, 8), 3);
});

test('fitCount: a chip that fits to the last pixel does not count, so the line cannot wrap', () => {
    assert.equal(fitCount(widths, 44, 334, 8), 2);
});

test('fitCount: at least one chip shows, whatever the width', () => {
    assert.equal(fitCount(widths, 44, 10, 8), 1);
    assert.equal(fitCount([], 44, 10, 8), 0);
});

test('fitCount: nine chips that fit only without "…" give nine; one pixel less gives fewer, with "…"', () => {
    const all = widths.reduce((sum, width) => sum + width, 0) + 8 * 8;
    assert.equal(fitCount(widths, 44, all + 1, 8), 9);
    // "…" and the first eight chips with their gaps are 790 px; the ninth chip needs 886 px.
    assert.equal(fitCount(widths, 44, all - 1, 8), 8);
});

// scale: a transform around the picker (a popover growing in) that draws everything smaller, as getBoundingClientRect reports it.
function fakeBrowser({ lineWidth = 328, chipWidths = widths, moreWidth = 44, connected = true, scale = 1 } = {}) {
    const calls = { observed: 0, disconnected: 0 };
    let resize = null;
    const chips = [...chipWidths, moreWidth].map(width => ({ getBoundingClientRect: () => ({ width: width * scale }) }));
    const row = { isConnected: connected, clientWidth: lineWidth, offsetWidth: lineWidth, getBoundingClientRect: () => ({ width: lineWidth * scale }) };
    const measureRow = { isConnected: connected, children: chips };
    const elements = { 'types-row': row, 'types-measure': measureRow };
    const env = {
        document: { getElementById: id => elements[id] ?? null, fonts: undefined },
        getComputedStyle: () => ({ columnGap: '8px' }),
        ResizeObserver: class {
            constructor(callback) { resize = callback; }
            observe() { calls.observed++; }
            disconnect() { calls.disconnected++; }
        },
    };
    return { env, row, calls, resize: () => resize() };
}

test('observe: tells the callback the count at once', () => {
    const { env } = fakeBrowser();
    const counts = [];

    create(env).observe('types-row', 'types-measure', count => counts.push(count));

    assert.deepEqual(counts, [2]);
});

test('observe: a picker drawn smaller by a growing popover (scale 0.96) gets the same count as at full size', () => {
    for (const lineWidth of [328, 640, 1000]) {
        const full = [];
        const grown = [];

        create(fakeBrowser({ lineWidth }).env).observe('types-row', 'types-measure', count => full.push(count));
        create(fakeBrowser({ lineWidth, scale: 0.96 }).env).observe('types-row', 'types-measure', count => grown.push(count));

        assert.deepEqual(grown, full, `line ${lineWidth}`);
    }
});

test('scaleOf: 1 without widths or within rounding, else the drawn width over the layout width', () => {
    assert.equal(scaleOf({}), 1);
    assert.equal(scaleOf({ getBoundingClientRect: () => ({ width: 0 }), offsetWidth: 300 }), 1);
    assert.equal(scaleOf({ getBoundingClientRect: () => ({ width: 300.4 }), offsetWidth: 300 }), 1);
    assert.equal(scaleOf({ getBoundingClientRect: () => ({ width: 288 }), offsetWidth: 300 }), 0.96);
});

test('observe: a resize with the same count calls nothing, a new count calls once', () => {
    const { env, row, resize } = fakeBrowser();
    const counts = [];
    create(env).observe('types-row', 'types-measure', count => counts.push(count));

    resize();
    row.clientWidth = 640;
    resize();
    resize();

    assert.deepEqual(counts, [2, 6]);
});

test('observe: a missing row or measuring row does nothing', () => {
    const { env } = fakeBrowser();
    const counts = [];

    create(env).observe('nope', 'types-measure', count => counts.push(count));
    create(env).observe('types-row', 'nope', count => counts.push(count));

    assert.deepEqual(counts, []);
});

test('stop: disconnects, and nothing more is called', () => {
    const { env, row, calls, resize } = fakeBrowser();
    const counts = [];
    const script = create(env);
    script.observe('types-row', 'types-measure', count => counts.push(count));

    script.stop();
    row.clientWidth = 1000;
    resize();

    assert.equal(calls.disconnected, 1);
    assert.deepEqual(counts, [2]);
});

test('a row that left the page is not measured', () => {
    const { env, row, resize } = fakeBrowser();
    const counts = [];
    const script = create(env);
    script.observe('types-row', 'types-measure', count => counts.push(count));

    row.isConnected = false;
    row.clientWidth = 1000;
    resize();

    assert.deepEqual(counts, [2]);
});
