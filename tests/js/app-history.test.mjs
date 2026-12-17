// Tests the history trail in src/RSipe.Client/wwwroot/js/app.js: it wraps pushState and replaceState so each entry's
// state keeps the address of the entry before it, and rsipe.history.previous() gives that address
// (Services/NavigationHistory.cs). It runs the real file in a fake browser with a history that keeps its entries.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

const start = 'http://rsipe.test/app/';

// A history that keeps its entries, as a browser does: a push drops the entries after the current one, and a move
// (Back, Forward) lands on an entry with the state it was saved with.
function fakeBrowser(startUrl = start, startState = null) {
    let entries = [{ state: startState, url: startUrl }];
    let index = 0;
    const resolve = url => (url === undefined ? entries[index].url : new URL(url, entries[index].url).href);
    return {
        entries: () => entries,
        history: {
            get state() { return entries[index].state; },
            pushState(state, unused, url) {
                entries = [...entries.slice(0, index + 1), { state, url: resolve(url) }];
                index++;
            },
            replaceState(state, unused, url) {
                entries[index] = { state, url: resolve(url) };
            },
        },
        location: {
            get href() { return entries[index].url; },
            get pathname() { return new URL(entries[index].url).pathname; },
        },
        go(delta) { index += delta; },
    };
}

function open(browser) {
    const { page } = runApp({ globals: browser });
    return {
        page,
        previous: () => page.rsipe.history.previous(),
        // What Blazor does: it pushes an entry with its own state object.
        push: url => page.history.pushState({ _index: browser.entries().length, userState: null }, '', url),
    };
}

test('the first entry has no entry before it', () => {
    const { previous } = open(fakeBrowser());
    assert.equal(previous(), null);
});

test('a push makes the start screen the entry before', () => {
    const { previous, push } = open(fakeBrowser());
    push('/app/recipes/1');
    assert.equal(previous(), start);
});

test('Back and Forward give the entry before the entry they land on', () => {
    const browser = fakeBrowser();
    const { previous, push } = open(browser);
    push('/app/recipes/1');
    push('/app/recipes/1/cook');
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
    browser.go(-1);
    assert.equal(previous(), start);
    browser.go(-1);
    assert.equal(previous(), null);
    browser.go(2);
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
});

test('a push after Back drops the entries ahead', () => {
    const browser = fakeBrowser();
    const { previous, push } = open(browser);
    push('/app/recipes/1');
    push('/app/recipes/1/cook');
    browser.go(-1);
    push('/app/account');
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
    assert.equal(browser.entries().length, 3);
});

test('a replace changes this entry and keeps the entry before', () => {
    const { page, previous, push } = open(fakeBrowser());
    push('/app/recipes/1');
    page.history.replaceState({ _index: 1, userState: null }, '', '/app/account');
    assert.equal(previous(), start);
    push('/app/settings');
    assert.equal(previous(), 'http://rsipe.test/app/account');
});

test('a replace on the first entry adds no entry before', () => {
    const { page, previous } = open(fakeBrowser());
    page.history.replaceState({ _index: 0, userState: null }, '', '/app/account');
    assert.equal(previous(), null);
    assert.equal(page.history.state.rsipePrevious, undefined);
});

test('a state that is not an object passes through unchanged', () => {
    const browser = fakeBrowser();
    const { page, previous } = open(browser);
    page.history.pushState(null, '', '/app/recipes/1');
    assert.equal(browser.entries()[1].state, null);
    assert.equal(previous(), null);
    page.history.replaceState('text', '', '/app/account');
    assert.equal(browser.entries()[1].state, 'text');
    assert.equal(previous(), null);
});

test('after Back and a replace, Forward still holds the old address', () => {
    const browser = fakeBrowser();
    const { page, previous, push } = open(browser);
    push('/app/recipes/1');
    push('/app/recipes/1/cook');
    browser.go(-1);
    page.history.replaceState({ _index: 1, userState: null }, '', '/app/account');
    browser.go(1);
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
});

test('the entry before is given without its #fragment', () => {
    const { previous, push } = open(fakeBrowser('http://rsipe.test/app/#top'));
    push('/app/recipes/1');
    assert.equal(previous(), start);
});

test('the state keeps the fields of the page that made it', () => {
    const browser = fakeBrowser();
    const { push } = open(browser);
    push('/app/recipes/1');
    assert.equal(browser.entries()[1].state._index, 1);
    assert.equal(browser.entries()[1].state.userState, null);
    assert.equal(browser.entries()[1].state.rsipePrevious, start);
});

test('a page that was reloaded still knows the entry before it', () => {
    const browser = fakeBrowser('http://rsipe.test/app/recipes/1', { _index: 1, userState: null, rsipePrevious: start });
    const { previous, push } = open(browser);
    assert.equal(previous(), start);
    push('/app/recipes/1/cook');
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
});
