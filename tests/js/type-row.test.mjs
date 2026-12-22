// Tests src/RSipe.Client/wwwroot/js/type-row.js, the browser side of the recipe type buttons: how many
// types fit on the first two lines, with "…" at the end of the second. It runs the real file with fakes for the browser. Needs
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

test('fitCount: two lines hold as many chips as fit with "…" at the end of line 2', () => {
    // At 328 px line 1 holds 86 + 80 + 100 and line 2 holds 78 + 90 + 96 (280 px): "…" (44) needs 332 px on line 2.
    // With five chips line 2 is 78 + 90 and "…" fits after them.
    assert.equal(fitCount(widths, 44, 328, 8), 5);
    // One pixel more than line 2 needs with six chips and "…": 332 + 0.5.
    assert.equal(fitCount(widths, 44, 332.5, 8), 6);
});

test('fitCount: all nine fit on two lines without "…" when the lines are wide enough', () => {
    // Line 1: 86 + 80 + 100 + 78 + 90 = 466; line 2: 96 + 70 + 82 + 88 = 360.
    assert.equal(fitCount(widths, 44, 480, 8), 9);
    // Three lines at 300 px, so some wait behind "…".
    assert.ok(fitCount(widths, 44, 300, 8) < 9);
});

test('fitCount: a chip that fits to the last pixel does not count, so the line cannot wrap', () => {
    assert.equal(fitCount(widths, 44, 332, 8), 5);
});

test('fitCount: at least one chip shows, whatever the width', () => {
    assert.equal(fitCount(widths, 44, 10, 8), 1);
    assert.equal(fitCount([], 44, 10, 8), 0);
});

test('fitCount: a width that holds eight chips and "…" on two lines gives eight', () => {
    // Line 1 holds 86 + 80 + 100 + 78 = 368 px (a fifth chip needs 466). Line 2 holds 90 + 96 + 70 + 82 = 362 px, and "…" fits after them
    // at 414 px; a ninth chip would need 458 px.
    assert.equal(fitCount(widths, 44, 450, 8), 8);
});

// scale: a transform around the picker (a popover growing in) that draws everything smaller, as getBoundingClientRect reports it.
function fakeBrowser({ lineWidth = 328, chipWidths = widths, moreWidth = 44, connected = true, scale = 1 } = {}) {
    const calls = { observed: 0, disconnected: 0 };
    let resize = null;
    const frames = [];
    const draw = () => frames.splice(0).forEach(frame => frame());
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
        requestAnimationFrame: callback => frames.push(callback),
    };
    // resize: the observer reports a new width, and the next frame is drawn.
    return { env, row, calls, resize: () => { resize(); draw(); }, report: () => resize(), draw };
}

test('observe: tells the callback the count at once', () => {
    const { env } = fakeBrowser();
    const counts = [];

    create(env).observe('types-row', 'types-measure', count => counts.push(count));

    assert.deepEqual(counts, [5]);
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

    assert.deepEqual(counts, [5, 9]);
});

test('observe: a new width is measured in the next frame, not inside the observer\'s call', () => {
    const { env, row, report, draw } = fakeBrowser();
    const counts = [];
    create(env).observe('types-row', 'types-measure', count => counts.push(count));

    row.clientWidth = 640;
    report();
    assert.deepEqual(counts, [5]);
    draw();

    assert.deepEqual(counts, [5, 9]);
});

test('stop: a frame that waits does nothing', () => {
    const { env, row, report, draw } = fakeBrowser();
    const counts = [];
    const script = create(env);
    script.observe('types-row', 'types-measure', count => counts.push(count));

    row.clientWidth = 1000;
    report();
    script.stop();
    draw();

    assert.deepEqual(counts, [5]);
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
    assert.deepEqual(counts, [5]);
});

test('a row that left the page is not measured', () => {
    const { env, row, resize } = fakeBrowser();
    const counts = [];
    const script = create(env);
    script.observe('types-row', 'types-measure', count => counts.push(count));

    row.isConnected = false;
    row.clientWidth = 1000;
    resize();

    assert.deepEqual(counts, [5]);
});
