// Tests the connection events of src/RSipe.Client/wwwroot/js/app.js (rsipe.visibility.subscribe, for Services/ApiStatus.cs):
// the browser's offline event tells .NET at once, the online event asks the health again, and the visibility
// change still asks .NET when the app comes back to the foreground. Needs only Node.
// From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A fake .NET object: records the calls of invokeMethodAsync.
function fakeListener() {
    const calls = [];
    return { calls, invokeMethodAsync: (method, ...args) => { calls.push([method, ...args]); return Promise.resolve(); } };
}

// Runs app.js in a page that records the window's and the document's event listeners by type.
function runPage() {
    const windowListeners = new Map();
    const documentListeners = new Map();
    const record = map => (type, listener) => {
        if (!map.has(type)) map.set(type, []);
        map.get(type).push(listener);
    };
    const { page } = runApp({
        document: { visibilityState: 'visible', addEventListener: record(documentListeners) },
        globals: { addEventListener: record(windowListeners) },
    });
    const fire = (map, type) => (map.get(type) ?? []).forEach(listener => listener());
    return { page, fireWindow: type => fire(windowListeners, type), fireDocument: type => fire(documentListeners, type) };
}

test('the browser going offline tells .NET at once', () => {
    const { page, fireWindow } = runPage();
    const listener = fakeListener();
    page.rsipe.visibility.subscribe(listener);

    fireWindow('offline');
    assert.deepEqual(listener.calls, [['OnBrowserOfflineAsync']]);
});

test('the browser back online asks the health again', () => {
    const { page, fireWindow } = runPage();
    const listener = fakeListener();
    page.rsipe.visibility.subscribe(listener);

    fireWindow('online');
    assert.deepEqual(listener.calls, [['OnBrowserOnlineAsync']]);
});

test('the app back in the foreground still asks .NET', () => {
    const { page, fireDocument } = runPage();
    const listener = fakeListener();
    page.rsipe.visibility.subscribe(listener);

    fireDocument('visibilitychange');
    assert.deepEqual(listener.calls, [['OnVisibleAsync']]);
});

// The connection icon uses rsipe.focus to move the focus to the title link (with the bottom bar: to Back or a tab)
// when the connection returns while its panel is open (Layout/ConnectionIcon.razor): the panel leaves the page with
// the icon.
test('rsipe.focus puts the focus on the first match that shows, and ignores a miss', () => {
    const focused = [];
    const element = (name, shows) => ({ focus: () => focused.push(name), getClientRects: () => (shows ? [{}] : []) });
    const matches = {
        '.app-title': [element('title', true)],
        '.app-title, .tab': [element('hidden title', false), element('tab', true)],
        '.hidden': [element('only', false)],
    };
    const { page } = runApp({ document: { querySelectorAll: selector => matches[selector] ?? [] } });

    page.rsipe.focus('.app-title');
    page.rsipe.focus('.app-title, .tab');
    page.rsipe.focus('.hidden');
    page.rsipe.focus('.missing');

    assert.deepEqual(focused, ['title', 'tab', 'only']);
});

// The editor's photo field uses rsipe.focusIfLost after its empty tile and preview replace each other
// (Components/PhotoField.razor).
test('rsipe.focusIfLost moves the focus without a scroll, and only when nothing has it', () => {
    const focused = [];
    const input = { focus: options => focused.push(options) };
    const body = {};
    const document = { body, activeElement: {}, querySelector: selector => (selector === '#dish-photo' ? input : null) };
    const { page } = runApp({ document });

    page.document.activeElement = {};
    page.rsipe.focusIfLost('#dish-photo');
    assert.deepEqual(focused, []);

    page.document.activeElement = page.document.body;
    page.rsipe.focusIfLost('#dish-photo');
    page.rsipe.focusIfLost('#missing');
    // The object comes from the fake browser's own realm, so its value is compared, not the object.
    assert.deepEqual(focused.map(options => options.preventScroll), [true]);
});
