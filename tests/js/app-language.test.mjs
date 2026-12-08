// Tests the language pick in src/RSipe.Client/wwwroot/js/app.js: it runs the real file in a fake
// browser and checks <html lang>. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');

// Runs app.js once with this navigator, and returns the page's global object. The navigator has no
// serviceWorker, so app.js skips the worker. A new browser call at the top of app.js needs its fake here.
function runApp(navigator) {
    const noop = () => {};
    const page = vm.createContext({
        navigator,
        document: { documentElement: { lang: '', dataset: {} }, addEventListener: noop, querySelector: () => null },
        addEventListener: noop,
        localStorage: { getItem: () => null, setItem: noop, removeItem: noop },
        console,
    });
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
