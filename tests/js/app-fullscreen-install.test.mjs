// Tests the Full screen and install offer parts of src/RSipe.Client/wwwroot/js/app.js (docs/features/cooking-mode.md
// and docs/features/install-banner.md). Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A fake .NET object: records the calls of invokeMethodAsync.
function fakeListener() {
    const calls = [];
    return { calls, invokeMethodAsync: (method, ...args) => { calls.push([method, ...args]); return Promise.resolve(); } };
}

// Runs app.js in a page with these display modes ('browser' by default) and returns it with its window listeners.
function runPage({ userAgent = 'Mozilla/5.0 (Linux; Android 16) Firefox/162.0', displayMode = 'browser', stored = {}, document = {}, ...globals } = {}) {
    const windowListeners = {};
    const documentListeners = {};
    const page = runApp({
        navigator: { language: 'en', userAgent },
        stored,
        document: {
            addEventListener: (type, listener) => { documentListeners[type] = listener; },
            removeEventListener: (type, listener) => { if (documentListeners[type] === listener) delete documentListeners[type]; },
            documentElement: { lang: '', dataset: {}, requestFullscreen: () => Promise.resolve() },
            ...document,
        },
        globals: {
            addEventListener: (type, listener) => { windowListeners[type] = listener; },
            matchMedia: query => ({ matches: query === `(display-mode: ${displayMode})`, addEventListener: () => {} }),
            ...globals,
        },
    });
    return { ...page, windowListeners, documentListeners };
}

test('install offer: a menu step on Android in a browser tab, none anywhere else', () => {
    const offered = runPage();
    assert.equal(offered.page.rsipe.install.subscribe(fakeListener()), 'menu');

    for (const variant of [
        { userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) Firefox/162.0' },
        { displayMode: 'standalone' },
        { displayMode: 'minimal-ui' },
        { displayMode: 'fullscreen' },
        { stored: { 'rsipe.install-closed': '1' } },
    ]) {
        assert.equal(runPage(variant).page.rsipe.install.subscribe(fakeListener()), '', JSON.stringify(variant));
    }
});

test('install offer: Chrome\'s install event gives the Install button, also when it came before the banner', async () => {
    const { page, windowListeners, values } = runPage({ userAgent: 'Mozilla/5.0 (Linux; Android 16) Chrome/158.0 Mobile' });
    let prompted = 0;
    let prevented = false;
    // The event comes first, as it does in Chrome: the page keeps it.
    windowListeners.beforeinstallprompt({
        preventDefault: () => { prevented = true; },
        prompt: () => { prompted++; return Promise.resolve(); },
        userChoice: Promise.resolve({ outcome: 'dismissed' }),
    });
    assert.ok(prevented, 'the browser\'s own mini bar is held back');

    const listener = fakeListener();
    assert.equal(page.rsipe.install.subscribe(listener), 'prompt');

    await page.rsipe.install.prompt();
    assert.equal(prompted, 1);
    // The member dismissed the dialog and the event works once: the offer falls back to the menu step.
    assert.deepEqual(listener.calls.at(-1), ['OnInstallOffer', 'menu']);
    assert.equal(values.has('rsipe.install-closed'), false);
});

test('install offer: accepting the browser\'s dialog hides the banner, also before the install ends', async () => {
    const { page, windowListeners, values } = runPage({ userAgent: 'Mozilla/5.0 (Linux; Android 16) Chrome/158.0 Mobile' });
    windowListeners.beforeinstallprompt({
        preventDefault() {},
        prompt: () => Promise.resolve(),
        userChoice: Promise.resolve({ outcome: 'accepted' }),
    });
    const listener = fakeListener();
    assert.equal(page.rsipe.install.subscribe(listener), 'prompt');

    await page.rsipe.install.prompt();
    assert.deepEqual(listener.calls.at(-1), ['OnInstallOffer', '']);
    assert.equal(values.get('rsipe.install-closed'), '1');
});

test('install offer: Close works for this page also when storage is blocked', () => {
    const { page } = runPage({ stored: null });
    const listener = fakeListener();
    assert.equal(page.rsipe.install.subscribe(listener), 'menu');
    page.rsipe.install.close();
    assert.deepEqual(listener.calls.at(-1), ['OnInstallOffer', '']);
});

test('install offer: an event after the banner shows changes the offer; installing or Close hides it for good', () => {
    const { page, windowListeners, values } = runPage();
    const listener = fakeListener();
    assert.equal(page.rsipe.install.subscribe(listener), 'menu');

    windowListeners.beforeinstallprompt({ preventDefault() {}, prompt: () => Promise.resolve() });
    assert.deepEqual(listener.calls.at(-1), ['OnInstallOffer', 'prompt']);

    windowListeners.appinstalled();
    assert.deepEqual(listener.calls.at(-1), ['OnInstallOffer', '']);
    assert.equal(values.get('rsipe.install-closed'), '1');

    const other = runPage();
    const otherListener = fakeListener();
    other.page.rsipe.install.subscribe(otherListener);
    other.page.rsipe.install.close();
    assert.deepEqual(otherListener.calls.at(-1), ['OnInstallOffer', '']);
    assert.equal(other.values.get('rsipe.install-closed'), '1');
});

test('full screen: no button without the API, or when the window is full screen already', () => {
    assert.equal(runPage({ document: { fullscreenEnabled: false } }).page.rsipe.fullscreen.subscribe(fakeListener()), false);
    assert.equal(runPage({ document: { fullscreenEnabled: true }, displayMode: 'fullscreen' }).page.rsipe.fullscreen.subscribe(fakeListener()), false);
    assert.equal(runPage({ document: { fullscreenEnabled: true } }).page.rsipe.fullscreen.subscribe(fakeListener()), true);
    // Full screen that this page started also matches display-mode: fullscreen, and keeps its button.
    assert.equal(runPage({ document: { fullscreenEnabled: true, fullscreenElement: {} }, displayMode: 'fullscreen' }).page.rsipe.fullscreen.subscribe(fakeListener()), true);
});

test('full screen: a tap starts or leaves it, the change reaches .NET, release leaves it and stops listening', async () => {
    let requested = 0;
    let exited = 0;
    const document = {
        fullscreenEnabled: true,
        fullscreenElement: null,
        documentElement: { lang: '', dataset: {}, requestFullscreen: () => { requested++; return Promise.resolve(); } },
        exitFullscreen: () => { exited++; return Promise.resolve(); },
    };
    const { page, documentListeners } = runPage({ document });
    // The page's own copy of the document: it holds fullscreenElement.
    const pageDocument = page.document;
    const listener = fakeListener();
    assert.equal(page.rsipe.fullscreen.subscribe(listener), true);

    page.rsipe.fullscreen.toggle();
    assert.equal(requested, 1);

    pageDocument.fullscreenElement = {};
    documentListeners.fullscreenchange();
    assert.deepEqual(listener.calls.at(-1), ['OnFullScreenChange', true]);

    page.rsipe.fullscreen.toggle();
    assert.equal(exited, 1);

    // Closing cooking mode while in full screen.
    page.rsipe.fullscreen.release();
    assert.equal(exited, 2);
    assert.equal(documentListeners.fullscreenchange, undefined);

    // Not in full screen any more: release leaves nothing to leave.
    pageDocument.fullscreenElement = null;
    page.rsipe.fullscreen.release();
    assert.equal(exited, 2);
});

test('full screen: a refused request is a warning, not an error', async () => {
    const document = {
        fullscreenEnabled: true,
        fullscreenElement: null,
        documentElement: { lang: '', dataset: {}, requestFullscreen: () => Promise.reject(new Error('not allowed')) },
    };
    const { page, warnings } = runPage({ document });
    page.rsipe.fullscreen.subscribe(fakeListener());
    page.rsipe.fullscreen.toggle();
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(warnings.length, 1);
    assert.match(warnings[0], /could not start full screen/);
});
