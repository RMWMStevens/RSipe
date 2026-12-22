// Tests the theme and style picks in src/RSipe.Client/wwwroot/js/app.js: it runs the real file in a fake
// browser and checks the data attributes on <html>, the theme-color meta and what is stored. Needs only
// Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp as runFakeApp } from './fake-app.mjs';

const dark = '#101216';
const light = '#f2f4f7';

// Runs app.js once in a fake page. device: 'dark', 'light', or null for a browser without
// matchMedia. stored: the localStorage values, or null for a browser that blocks localStorage.
function runApp({ device = 'dark', stored = {} } = {}) {
    const meta = { content: dark, setAttribute(name, value) { this[name] = value; } };
    const deviceListeners = [];
    const query = { matches: device === 'dark', addEventListener: (type, listener) => deviceListeners.push(listener) };
    const { page, values, warnings } = runFakeApp({
        document: { querySelector: selector => (selector === 'meta[name="theme-color"]' ? meta : null) },
        stored,
        globals: device ? { matchMedia: () => query } : {},
    });
    return {
        page,
        meta,
        values,
        warnings,
        theme: () => page.document.documentElement.dataset.theme,
        // The attributes on <html> besides data-theme: those absent are not in the object.
        style() {
            const { theme, ...style } = page.document.documentElement.dataset;
            return style;
        },
        deviceTurns(to) {
            query.matches = to === 'dark';
            deviceListeners.forEach(listener => listener());
        },
    };
}

const cases = [
    { name: 'nothing stored on a dark device', device: 'dark', stored: {}, expected: 'dark' },
    { name: 'nothing stored on a light device', device: 'light', stored: {}, expected: 'light' },
    { name: 'Light stored on a dark device', device: 'dark', stored: { 'rsipe.theme': 'light' }, expected: 'light' },
    { name: 'Dark stored on a light device', device: 'light', stored: { 'rsipe.theme': 'dark' }, expected: 'dark' },
    { name: 'an unknown stored value on a light device', device: 'light', stored: { 'rsipe.theme': 'blue' }, expected: 'light' },
    { name: 'a browser without matchMedia', device: null, stored: {}, expected: 'dark' },
];

for (const { name, device, stored, expected } of cases) {
    test(`${name} gives ${expected}`, () => {
        const app = runApp({ device, stored });

        assert.equal(app.theme(), expected);
        assert.equal(app.meta.content, expected === 'dark' ? dark : light);
    });
}

test('with nothing stored, the open app follows the device', () => {
    const app = runApp({ device: 'dark' });

    app.deviceTurns('light');
    assert.equal(app.theme(), 'light');
    assert.equal(app.meta.content, light);

    app.deviceTurns('dark');
    assert.equal(app.theme(), 'dark');
    assert.equal(app.meta.content, dark);
});

test('with a stored choice, the open app ignores the device', () => {
    const app = runApp({ device: 'dark', stored: { 'rsipe.theme': 'dark' } });

    app.deviceTurns('light');

    assert.equal(app.theme(), 'dark');
});

test('a pick applies at once and is stored; Device removes it', () => {
    const app = runApp({ device: 'dark' });
    assert.equal(app.page.rsipe.theme.choice(), 'system');

    app.page.rsipe.theme.choose('light');
    assert.equal(app.theme(), 'light');
    assert.equal(app.meta.content, light);
    assert.equal(app.values.get('rsipe.theme'), 'light');
    assert.equal(app.page.rsipe.theme.choice(), 'light');

    app.page.rsipe.theme.choose('system');
    assert.equal(app.theme(), 'dark');
    assert.equal(app.values.has('rsipe.theme'), false);
    assert.equal(app.page.rsipe.theme.choice(), 'system');
});

test('rsipe.theme.device() says what Device gives now', () => {
    const app = runApp({ device: 'light', stored: { 'rsipe.theme': 'dark' } });
    assert.equal(app.page.rsipe.theme.device(), 'light');

    app.deviceTurns('dark');
    assert.equal(app.page.rsipe.theme.device(), 'dark');
});

test('without localStorage, the app follows the device and a pick lasts the visit', () => {
    const app = runApp({ device: 'light', stored: null });
    assert.equal(app.theme(), 'light');

    app.page.rsipe.theme.choose('dark');
    assert.equal(app.theme(), 'dark');
    assert.equal(app.page.rsipe.theme.choice(), 'dark');
    assert.ok(app.warnings.some(warning => warning.includes('localStorage')), 'a console warning');
});

const styles = [
    { name: 'nothing stored', stored: {}, expected: { look: 'calm' } },
    { name: 'the Ink look', stored: { 'rsipe.look': 'ink' }, expected: { look: 'ink' } },
    { name: 'an unknown look, accent and text size', stored: { 'rsipe.look': 'loud', 'rsipe.accent': 'red', 'rsipe.textSize': 'huge' }, expected: { look: 'calm' } },
    { name: 'an accent of the look', stored: { 'rsipe.accent': 'green' }, expected: { look: 'calm', accent: 'green' } },
    { name: "the look's own accent, stored", stored: { 'rsipe.look': 'ink', 'rsipe.accent': 'yellow' }, expected: { look: 'ink' } },
    { name: 'an accent Calm does not offer', stored: { 'rsipe.accent': 'yellow' }, expected: { look: 'calm' } },
    { name: 'an accent Ink does not offer', stored: { 'rsipe.look': 'ink', 'rsipe.accent': 'graphite' }, expected: { look: 'ink' } },
    { name: "Calm's own accent in Ink", stored: { 'rsipe.look': 'ink', 'rsipe.accent': 'blue' }, expected: { look: 'ink', accent: 'blue' } },
    { name: 'Large text', stored: { 'rsipe.textSize': 'large' }, expected: { look: 'calm', text: 'large' } },
    { name: 'Larger text', stored: { 'rsipe.textSize': 'larger' }, expected: { look: 'calm', text: 'larger' } },
];

for (const { name, stored, expected } of styles) {
    test(`${name} sets ${JSON.stringify(expected)}`, () => {
        assert.deepEqual(runApp({ stored }).style(), expected);
    });
}

test('the theme-color follows the look and the theme', () => {
    const app = runApp({ device: 'dark', stored: { 'rsipe.look': 'ink' } });
    assert.equal(app.meta.content, '#131313');

    app.deviceTurns('light');
    assert.equal(app.meta.content, '#f9f9f7');

    app.page.rsipe.theme.chooseLook('calm');
    assert.equal(app.meta.content, light);
});

test('a style pick applies at once and is stored', () => {
    const app = runApp();
    const theme = app.page.rsipe.theme;

    theme.chooseLook('ink');
    theme.chooseAccent('plum');
    theme.chooseTextSize('large');

    assert.deepEqual(app.style(), { look: 'ink', accent: 'plum', text: 'large' });
    assert.deepEqual([theme.look(), theme.accent(), theme.textSize()], ['ink', 'plum', 'large']);
    assert.deepEqual(['rsipe.look', 'rsipe.accent', 'rsipe.textSize'].map(key => app.values.get(key)), ['ink', 'plum', 'large']);

    theme.chooseTextSize('normal');
    assert.deepEqual(app.style(), { look: 'ink', accent: 'plum' });
});

test('a kept accent the look does not offer comes back with a look that does', () => {
    const app = runApp();
    const theme = app.page.rsipe.theme;
    theme.chooseAccent('graphite');

    theme.chooseLook('ink');
    assert.equal(theme.accent(), 'yellow');
    assert.deepEqual(app.style(), { look: 'ink' });

    theme.chooseLook('calm');
    assert.equal(theme.accent(), 'graphite');
    assert.equal(app.values.get('rsipe.accent'), 'graphite');
});

test('without localStorage, a style pick lasts the visit', () => {
    const app = runApp({ stored: null });

    app.page.rsipe.theme.chooseLook('ink');
    app.page.rsipe.theme.chooseAccent('green');

    assert.deepEqual(app.style(), { look: 'ink', accent: 'green' });
});
