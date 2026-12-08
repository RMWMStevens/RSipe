// Tests the theme pick in src/RSipe.Client/wwwroot/js/app.js: it runs the real file in a fake browser
// and checks data-theme on <html>, the theme-color meta and what is stored. Needs only Node. From the
// repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');
const dark = '#232323';
const light = '#f8f8f8';

// Runs app.js once in a fake page. device: 'dark', 'light', or null for a browser without
// matchMedia. stored: the localStorage values, or null for a browser that blocks localStorage.
// The navigator has no serviceWorker, so app.js skips the worker.
function runApp({ device = 'dark', stored = {} } = {}) {
    const noop = () => {};
    const meta = { content: dark, setAttribute(name, value) { this[name] = value; } };
    const deviceListeners = [];
    const query = { matches: device === 'dark', addEventListener: (type, listener) => deviceListeners.push(listener) };
    const values = new Map(Object.entries(stored ?? {}));
    const warnings = [];
    const page = vm.createContext({
        navigator: { language: 'en' },
        document: {
            documentElement: { lang: '', dataset: {} },
            addEventListener: noop,
            querySelector: selector => (selector === 'meta[name="theme-color"]' ? meta : null),
        },
        addEventListener: noop,
        console: { ...console, warn: (...args) => warnings.push(args.join(' ')) },
    });
    if (stored === null) {
        Object.defineProperty(page, 'localStorage', { get() { throw new Error('localStorage is blocked'); } });
    } else {
        page.localStorage = { getItem: key => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: key => values.delete(key) };
    }
    if (device) {
        page.matchMedia = () => query;
    }
    page.window = page;
    vm.runInContext(appScript, page, { filename: 'app.js' });
    return {
        page,
        meta,
        values,
        warnings,
        theme: () => page.document.documentElement.dataset.theme,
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

test('a pick applies at once and is stored; Same as device removes it', () => {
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

test('rsipe.theme.device() says what Same as device gives now', () => {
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
