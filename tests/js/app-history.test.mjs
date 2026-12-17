// Tests the history trail in src/RSipe.Client/wwwroot/js/app.js: it wraps pushState and replaceState and listens to
// popstate, so rsipe.history.previous() gives the address of the entry before this one (Services/NavigationHistory.cs).
// It runs the real file in a fake browser with a history that keeps its entries. Needs only Node. From the repo root:
// node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A history that keeps its entries, as a browser does: a push drops the entries after the current one, and a move
// (Back, Forward) tells the page with a popstate event that holds the state of the entry it lands on.
function fakeBrowser(startUrl = 'http://rsipe.test/app/', startState = null) {
    let entries = [{ state: startState, url: startUrl }];
    let index = 0;
    const listeners = new Map();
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
        addEventListener(type, listener) {
            listeners.set(type, [...(listeners.get(type) ?? []), listener]);
        },
        go(delta) {
            index += delta;
            (listeners.get('popstate') ?? []).forEach(listener => listener({ state: entries[index].state }));
        },
    };
}

function start(browser) {
    const { page } = runApp({ globals: browser });
    return {
        page,
        previous: () => page.rsipe.history.previous(),
        // What Blazor does: it pushes an entry with its own state object.
        push: url => page.history.pushState({ _index: browser.entries().length, userState: null }, '', url),
    };
}

test('the first entry has no entry before it', () => {
    const { previous } = start(fakeBrowser());
    assert.equal(previous(), null);
});

test('a push makes the start screen the entry before', () => {
    const { previous, push } = start(fakeBrowser());
    push('/app/recipes/1');
    assert.equal(previous(), 'http://rsipe.test/app/');
});

test('Back moves the entry before, and a push after Back drops the entries ahead', () => {
    const browser = fakeBrowser();
    const { previous, push } = start(browser);
    push('/app/recipes/1');
    push('/app/recipes/1/cook');
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
    browser.go(-1);
    assert.equal(previous(), 'http://rsipe.test/app/');
    push('/app/account');
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
    assert.equal(browser.entries().length, 3);
});

test('a replace changes this entry and not the one before', () => {
    const { page, previous, push } = start(fakeBrowser());
    push('/app/recipes/1');
    page.history.replaceState({ _index: 1, userState: null }, '', '/app/account');
    assert.equal(previous(), 'http://rsipe.test/app/');
    push('/app/settings');
    assert.equal(previous(), 'http://rsipe.test/app/account');
});

test('an address without its #fragment', () => {
    const { previous, push } = start(fakeBrowser('http://rsipe.test/app/#top'));
    push('/app/recipes/1');
    assert.equal(previous(), 'http://rsipe.test/app/');
});

test('the state keeps the fields of the page that made it', () => {
    const browser = fakeBrowser();
    const { push } = start(browser);
    push('/app/recipes/1');
    assert.equal(browser.entries()[1].state._index, 1);
    assert.equal(browser.entries()[1].state.userState, null);
    assert.equal(browser.entries()[1].state.rsipePosition, 1);
});

test('a page that was reloaded does not know the entries before it', () => {
    const browser = fakeBrowser('http://rsipe.test/app/recipes/1', { _index: 3, rsipePosition: 3 });
    const { previous, push } = start(browser);
    assert.equal(previous(), null);
    push('/app/recipes/1/cook');
    assert.equal(previous(), 'http://rsipe.test/app/recipes/1');
});

test('a move onto an entry with no position forgets the trail', () => {
    const browser = fakeBrowser();
    const { previous, push } = start(browser);
    push('/app/recipes/1');
    push('/app/recipes/1/cook');
    browser.go(-2);
    assert.equal(previous(), null);
    push('/app/account');
    assert.equal(previous(), 'http://rsipe.test/app/');
});
