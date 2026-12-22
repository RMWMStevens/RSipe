// Tests the history trail in src/RSipe.Client/wwwroot/js/app.js: it wraps pushState and replaceState so each entry's
// state keeps the address of the entry before it, and rsipe.history.previous() gives that address
// (Services/NavigationHistory.cs). It also tests the start on a popup menu's entry, which app.js takes off, and
// rsipe.history.entryState(). It runs the real file in a fake browser with a history that keeps its entries.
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
            back() { index--; },
            go(delta) { index += delta; },
            get length() { return entries.length; },
        },
        location: {
            get href() { return entries[index].url; },
            get pathname() { return new URL(entries[index].url).pathname; },
        },
        go(delta) { index += delta; },
    };
}

function open(browser, extra = {}) {
    const { page } = runApp({ globals: { URL, ...browser, ...extra } });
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
    page.history.pushState('text', '', '/app/account');
    assert.equal(browser.entries()[2].state, 'text');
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

// A start on the entry of a popup menu (the page was reloaded with the menu open): the first Back must go to the page before.
const recipeAddress = 'http://rsipe.test/app/recipes/1';

test('a start on a popup menu entry takes it off', () => {
    const fresh = fakeBrowser(start);
    fresh.history.pushState({ _index: 1, userState: null }, '', recipeAddress);
    fresh.history.pushState({ _index: 2, userState: 'popup-menu' }, '', recipeAddress);
    open(fresh);
    assert.equal(fresh.history.state.userState, null);
    assert.equal(fresh.location.href, recipeAddress);
    assert.equal(fresh.history.length, 3);
});

test('a start on any other entry takes nothing off', () => {
    for (const state of [null, 'cooking-from-recipe', 'cooking-overview', 'cooking-overview-from-recipe', 'something-else']) {
        const fresh = fakeBrowser(start);
        fresh.history.pushState({ _index: 1, userState: state }, '', recipeAddress);
        const before = fresh.history.length;
        open(fresh);
        assert.equal(fresh.history.state.userState, state, `state ${state}`);
        assert.equal(fresh.location.href, recipeAddress, `state ${state}`);
        assert.equal(fresh.history.length, before, `state ${state}`);
    }
});

test('a start with no state or a state that is not an object takes nothing off', () => {
    for (const state of [null, 'text', 5]) {
        const fresh = fakeBrowser(start, state);
        open(fresh);
        assert.equal(fresh.location.href, start);
    }
});

test('entryState gives the state a page was pushed with, or null', () => {
    const browser = fakeBrowser();
    const { page, push } = open(browser);
    assert.equal(page.rsipe.history.entryState(), null);
    page.history.pushState({ _index: 1, userState: 'cooking-from-recipe' }, '', '/app/recipes/1/cook');
    assert.equal(page.rsipe.history.entryState(), 'cooking-from-recipe');
    push('/app/recipes/1');
    assert.equal(page.rsipe.history.entryState(), null);
    page.history.pushState('text', '', '/app/account');
    assert.equal(page.rsipe.history.entryState(), null);
    page.history.pushState({ _index: 4, userState: 5 }, '', '/app/settings');
    assert.equal(page.rsipe.history.entryState(), null);
});

// The editor's own entries: rsipe.history.editorDepth() counts them and editorBefore() gives the address before the first one
// (Services/NavigationHistory.cs, LeaveEditorAsync).
const editor = page => ({ depth: page.rsipe.history.editorDepth(), before: page.rsipe.history.editorBefore() });

test('an editor entry is not known on a page that is not the editor', () => {
    const { page, push } = open(fakeBrowser());
    assert.deepEqual(editor(page), { depth: 0, before: null });
    push('/app/recipes/1');
    assert.deepEqual(editor(page), { depth: 0, before: null });
});

test('the editor opened from the recipe counts its pages, and the entry before is the recipe', () => {
    const { page, push } = open(fakeBrowser());
    push('/app/recipes/7');
    push('/app/recipes/7/edit');
    assert.deepEqual(editor(page), { depth: 1, before: 'http://rsipe.test/app/recipes/7' });
    push('/app/recipes/7/edit/ingredients');
    push('/app/recipes/7/edit/steps');
    assert.deepEqual(editor(page), { depth: 3, before: 'http://rsipe.test/app/recipes/7' });
});

test('a new recipe from the start screen has the start screen before the editor, also after its first save replaced the entry', () => {
    const { page, push } = open(fakeBrowser());
    push('/app/recipes/new');
    assert.deepEqual(editor(page), { depth: 1, before: start });
    page.history.replaceState({ _index: 1, userState: null }, '', '/app/recipes/12/edit');
    assert.deepEqual(editor(page), { depth: 1, before: start });
    push('/app/recipes/12/edit/ingredients');
    assert.deepEqual(editor(page), { depth: 2, before: start });
});

test('Back inside the editor and a push count from the entry it landed on', () => {
    const browser = fakeBrowser();
    const { page, push } = open(browser);
    push('/app/recipes/7/edit');
    push('/app/recipes/7/edit/ingredients');
    push('/app/recipes/7/edit/steps');
    browser.go(-1);
    assert.equal(editor(page).depth, 2);
    push('/app/recipes/7/edit/steps');
    assert.equal(editor(page).depth, 3);
});

test('a window that starts in the editor has no entry before it, and the pushes after it still count', () => {
    const { page, push } = open(fakeBrowser('http://rsipe.test/app/recipes/7/edit/steps'));
    assert.deepEqual(editor(page), { depth: 0, before: null });
    push('/app/recipes/7/edit/ingredients');
    assert.deepEqual(editor(page), { depth: 2, before: null });
});

test('the import that replaces its own entry with the new recipe starts an editor visit before the entry the import had', () => {
    const { page, push } = open(fakeBrowser());
    push('/app/recipes/import');
    page.history.replaceState({ _index: 1, userState: null }, '', '/app/recipes/new');
    assert.deepEqual(editor(page), { depth: 1, before: start });
});

test('a push to a page that is not the editor leaves no editor entry', () => {
    const { page, push } = open(fakeBrowser());
    push('/app/recipes/7/edit');
    push('/app/recipes/7');
    assert.deepEqual(editor(page), { depth: 0, before: null });
});

test('a page that was reloaded in the editor still knows the depth', () => {
    const state = { _index: 3, userState: null, rsipePrevious: 'http://rsipe.test/app/recipes/7/edit/ingredients', rsipeEditor: { depth: 3, before: start } };
    const { page } = open(fakeBrowser('http://rsipe.test/app/recipes/7/edit/steps', state));
    assert.deepEqual(editor(page), { depth: 3, before: start });
});

test('an address that only holds the words of the editor is no editor address', () => {
    const { page, push } = open(fakeBrowser());
    push('/app/recipes/7/variations/3/edit');
    assert.equal(editor(page).depth, 0);
    push('/app/recipes/7/edit/steps');
    assert.equal(editor(page).depth, 1);
});

test('goAndWait makes the move and settles at the next popstate', async () => {
    const browser = fakeBrowser();
    const listeners = new Set();
    const { page, push } = open(browser, {
        addEventListener: (type, listener) => { if (type === 'popstate') listeners.add(listener); },
        removeEventListener: (type, listener) => listeners.delete(listener),
        setTimeout: () => 1,
        clearTimeout: () => {},
    });
    push('/app/recipes/7');
    push('/app/recipes/7/edit');
    // The script has a popstate listener of its own for the page motion.
    const own = listeners.size;
    let settled = null;
    const waiting = page.rsipe.history.goAndWait(-2).then(moved => { settled = moved; });
    assert.equal(browser.location.href, start);
    await Promise.resolve();
    assert.equal(settled, null);
    [...listeners].forEach(listener => listener());
    await waiting;
    assert.equal(settled, true);
    assert.equal(listeners.size, own);
});

test('goAndWait resolves false, with a warning, after a second when no popstate comes', async () => {
    const timers = [];
    const warnings = [];
    const { page } = open(fakeBrowser(), {
        setTimeout: (callback, milliseconds) => timers.push({ callback, milliseconds }),
        clearTimeout: () => {},
        removeEventListener: () => {},
        console: { warn: message => warnings.push(message) },
    });
    const waiting = page.rsipe.history.goAndWait(0);
    assert.equal(timers[0].milliseconds, 1000);
    timers[0].callback();
    assert.equal(await waiting, false);
    assert.equal(warnings.length, 1);
});

// A control that is off while its call runs has aria-disabled="true": a click on it, or on what is inside it, is stopped.
test('a click on a button or an input with aria-disabled is stopped before it reaches the page', () => {
    const listeners = [];
    class FakeElement {
        constructor(tag, off) { this.tag = tag; this.off = off; }
        closest(selector) { return this.off && selector.split(', ').includes(`${this.tag}[aria-disabled="true"]`) ? this : null; }
    }
    const { page } = open(fakeBrowser(), {
        Element: FakeElement,
        addEventListener: (type, listener, capture) => listeners.push({ type, listener, capture }),
    });
    const click = listeners.find(entry => entry.type === 'click');
    assert.ok(click, 'a click listener');
    assert.equal(click.capture, true, 'it runs before the page\'s own listeners');

    for (const [tag, off, stopped] of [['button', true, true], ['button', false, false], ['input', true, true], ['input', false, false]]) {
        const calls = [];
        click.listener({ target: new FakeElement(tag, off), preventDefault: () => calls.push('default'), stopPropagation: () => calls.push('stop') });
        assert.deepEqual(calls, stopped ? ['default', 'stop'] : [], `${tag}, aria-disabled ${off}`);
    }
    click.listener({ target: {}, preventDefault: () => assert.fail('no element'), stopPropagation: () => assert.fail('no element') });
    assert.ok(page);
});

// A pick on a select that is off while its call runs is undone: the value goes back to the option Blazor marked
// selected, and the event is stopped, so Blazor never sees the pick. A select that is not off is left alone.
test('a change on a select with aria-disabled puts the pick back and stops the event', () => {
    const listeners = [];
    class FakeSelect {
        constructor(off) { this.off = off; this.value = 'picked'; }
        matches(selector) { return selector === 'select[aria-disabled="true"]' && this.off; }
        querySelector(selector) { return selector === 'option[selected]' ? { value: 'kept' } : null; }
    }
    const { page } = open(fakeBrowser(), {
        Element: FakeSelect,
        addEventListener: (type, listener, capture) => listeners.push({ type, listener, capture }),
    });
    const change = listeners.find(entry => entry.type === 'change');
    assert.ok(change, 'a change listener');
    assert.equal(change.capture, true, 'it runs before the page\'s own listeners');

    const off = new FakeSelect(true);
    const calls = [];
    change.listener({ target: off, stopPropagation: () => calls.push('stop') });
    assert.equal(off.value, 'kept', 'the pick goes back to the option marked selected');
    assert.deepEqual(calls, ['stop'], 'the event is stopped');

    const on = new FakeSelect(false);
    const callsOn = [];
    change.listener({ target: on, stopPropagation: () => callsOn.push('stop') });
    assert.equal(on.value, 'picked', 'a select that is not off keeps its pick');
    assert.deepEqual(callsOn, [], 'the event is left alone');
    assert.ok(page);
});
