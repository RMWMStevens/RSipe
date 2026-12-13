// Tests the language pick in src/RSipe.Client/wwwroot/js/app.js: it runs the real file in a fake
// browser and checks <html lang>. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');

// Runs app.js once with this navigator, and returns the page's global object. The navigator has no
// serviceWorker, so app.js skips the worker. A new browser call at the top of app.js needs its fake here.
// stored: the localStorage values, or null for a browser that blocks localStorage. page.values holds them.
function runApp(navigator, stored = {}) {
    const noop = () => {};
    const values = new Map(Object.entries(stored ?? {}));
    const page = vm.createContext({
        navigator,
        document: { documentElement: { lang: '', dataset: {} }, addEventListener: noop, querySelector: () => null },
        addEventListener: noop,
        console: { ...console, warn: noop },
    });
    if (stored === null) {
        Object.defineProperty(page, 'localStorage', { get() { throw new Error('localStorage is blocked'); } });
    } else {
        page.localStorage = { getItem: key => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: key => values.delete(key) };
    }
    page.values = values;
    page.window = page;
    vm.runInContext(appScript, page, { filename: 'app.js' });
    return page;
}

// The same rule as the landing page on /: the first Dutch or English language in the list decides.
const cases = [
    { languages: ['de-DE', 'nl'], expected: 'nl' },
    { languages: ['de-DE', 'de', 'nl', 'en'], expected: 'nl' },
    { languages: ['en-US', 'nl'], expected: 'en' },
    { languages: ['fr', 'en-GB', 'nl'], expected: 'en' },
    { languages: ['nl-BE'], expected: 'nl' },
    { languages: ['NL'], expected: 'nl' },
    { languages: ['de-DE'], expected: 'en' },
];

for (const { languages, expected } of cases) {
    test(`[${languages.join(', ')}] gives ${expected}`, () => {
        const page = runApp({ languages, language: languages[0] });

        assert.equal(page.document.documentElement.lang, expected);
    });
}

test('an empty list falls back to navigator.language', () => {
    const page = runApp({ languages: [], language: 'nl-NL' });

    assert.equal(page.document.documentElement.lang, 'nl');
});

test('no list falls back to navigator.language', () => {
    const page = runApp({ language: 'nl-NL' });

    assert.equal(page.document.documentElement.lang, 'nl');
});

test('no language at all gives en', () => {
    const page = runApp({});

    assert.equal(page.document.documentElement.lang, 'en');
});

// AppCulture.cs reads the language through rsipe.language().
test('rsipe.language() returns the picked language', () => {
    const page = runApp({ languages: ['de-DE', 'nl'], language: 'de-DE' });

    assert.equal(page.rsipe.language(), 'nl');
});

// The choice on the Settings page (rsipe.language in localStorage) wins over the browser's list.
const stored = [
    { name: 'nl stored in an English browser', languages: ['en-US'], stored: { 'rsipe.language': 'nl' }, expected: 'nl' },
    { name: 'en stored in a Dutch browser', languages: ['nl-NL'], stored: { 'rsipe.language': 'en' }, expected: 'en' },
    { name: 'an invalid value falls back to the browser', languages: ['nl-NL'], stored: { 'rsipe.language': 'de' }, expected: 'nl' },
    { name: 'nothing stored follows the browser', languages: ['nl-NL'], stored: {}, expected: 'nl' },
    { name: 'a blocked localStorage follows the browser', languages: ['nl-NL'], stored: null, expected: 'nl' },
];

for (const { name, languages, stored: values, expected } of stored) {
    test(name, () => {
        const page = runApp({ languages, language: languages[0] }, values);

        assert.equal(page.document.documentElement.lang, expected);
        assert.equal(page.rsipe.language(), expected);
    });
}

test('languageChoice reads the stored choice and what Same as device gives', () => {
    const page = runApp({ languages: ['nl-NL'] }, { 'rsipe.language': 'en' });

    assert.equal(page.rsipe.languageChoice.choice(), 'en');
    assert.equal(page.rsipe.languageChoice.device(), 'nl');
});

test('languageChoice.choose keeps a pick, and Same as device removes it', () => {
    const page = runApp({ languages: ['en-US'] });

    assert.equal(page.rsipe.languageChoice.choice(), 'system');
    assert.equal(page.rsipe.languageChoice.choose('nl'), true);
    assert.equal(page.values.get('rsipe.language'), 'nl');
    assert.equal(page.rsipe.languageChoice.choice(), 'nl');
    // The page keeps its language until the app restarts.
    assert.equal(page.rsipe.language(), 'en');

    assert.equal(page.rsipe.languageChoice.choose('system'), true);
    assert.equal(page.values.has('rsipe.language'), false);
    assert.equal(page.rsipe.languageChoice.choice(), 'system');
});

test('languageChoice.choose stores nothing else than nl or en', () => {
    const page = runApp({ languages: ['en-US'] });

    page.rsipe.languageChoice.choose('de');

    assert.equal(page.values.has('rsipe.language'), false);
    assert.equal(page.rsipe.languageChoice.choice(), 'system');
});

test('languageChoice.choose without localStorage returns false and keeps the choice', () => {
    const page = runApp({ languages: ['en-US'] }, null);

    assert.equal(page.rsipe.languageChoice.choose('nl'), false);
    assert.equal(page.rsipe.languageChoice.choice(), 'system');
});
