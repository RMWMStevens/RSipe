// Tests the wide-window part of src/RSipe.Client/wwwroot/js/app.js (rsipe.wide, for Services/WideScreen.cs): it uses the query of
// css/wide-layout.css, returns whether the window is wide now, and tells .NET when that changes. Needs only Node.
// From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

const wideQuery = 'screen and (min-width: 840px) and (min-height: 480px)';

// A fake .NET object: records the calls of invokeMethodAsync.
function fakeListener() {
    const calls = [];
    return { calls, invokeMethodAsync: (method, ...args) => { calls.push([method, ...args]); return Promise.resolve(); } };
}

// Runs app.js in a page whose window is wide or not; the query's change listeners are in `listeners`.
function runPage({ matches = false, noMatchMedia = false } = {}) {
    const listeners = [];
    const queries = [];
    const query = { matches, addEventListener: (type, listener) => { if (type === 'change') listeners.push(listener); } };
    const { page } = runApp({
        globals: noMatchMedia ? {} : { matchMedia: text => { queries.push(text); return query; } },
    });
    return { page, query, listeners, queries };
}

test('the window is wide now: subscribe says so', () => {
    assert.equal(runPage({ matches: true }).page.rsipe.wide.subscribe(fakeListener()), true);
    assert.equal(runPage({ matches: false }).page.rsipe.wide.subscribe(fakeListener()), false);
});

test('.NET hears each time the window crosses the size', () => {
    const { page, query, listeners } = runPage({ matches: false });
    const listener = fakeListener();
    page.rsipe.wide.subscribe(listener);

    query.matches = true;
    listeners.forEach(change => change());
    query.matches = false;
    listeners.forEach(change => change());

    assert.deepEqual(listener.calls, [['OnChanged', true], ['OnChanged', false]]);
});

test('a browser without matchMedia is never wide', () => {
    assert.equal(runPage({ noMatchMedia: true }).page.rsipe.wide.subscribe(fakeListener()), false);
});

test('the query is the one of css/wide-layout.css', () => {
    const { page, queries } = runPage();
    page.rsipe.wide.subscribe(fakeListener());
    const css = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/css/wide-layout.css', import.meta.url), 'utf8');

    assert.deepEqual(queries.filter(text => text.includes('840px')), [wideQuery]);
    assert.ok(css.includes(`@media ${wideQuery}`), 'wide-layout.css uses the same query');
});
