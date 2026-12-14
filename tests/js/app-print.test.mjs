// Tests the print button's script and the tab title in src/RSipe.Client/wwwroot/js/app.js: it runs the
// real file in a fake browser. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');

// Runs app.js once in a fake page. standalone: the value of navigator.standalone (only an iPhone or
// iPad Home Screen app has it, as true). beforePrint: whether the fake window.print() fires the
// beforeprint event, as a working print does. Timers are fake: a test runs one with `app.timers[0].callback()`.
function runApp({ standalone, beforePrint }) {
    const noop = () => {};
    const listeners = new Map();
    const timers = [];
    const page = vm.createContext({
        navigator: { language: 'en', standalone },
        document: {
            title: 'RSipe',
            documentElement: { lang: '', dataset: {} },
            addEventListener: noop,
            querySelector: () => null,
        },
        addEventListener: (type, listener) => listeners.set(type, [...(listeners.get(type) ?? []), listener]),
        removeEventListener: (type, listener) => listeners.set(type, (listeners.get(type) ?? []).filter(item => item !== listener)),
        setTimeout: (callback, milliseconds) => timers.push({ callback, milliseconds }),
        localStorage: { getItem: () => null, setItem: noop, removeItem: noop },
        console,
    });
    const app = { prints: 0, timers, listeners, page };
    page.print = () => {
        app.prints++;
        if (beforePrint) {
            (listeners.get('beforeprint') ?? []).forEach(listener => listener());
        }
    };
    page.window = page;
    vm.runInContext(appScript, page, { filename: 'app.js' });
    return app;
}

test('the title is set from the recipe name', () => {
    const app = runApp({});

    app.page.rsipe.print.setTitle('Chicken satay');
    assert.equal(app.page.document.title, 'Chicken satay');

    app.page.rsipe.print.setTitle(null);
    assert.equal(app.page.document.title, 'RSipe');
});

test('outside an iPhone or iPad app, print opens the dialog and starts nothing to wait for', async () => {
    const app = runApp({ standalone: undefined, beforePrint: true });

    assert.equal(await app.page.rsipe.print.start(), true);
    assert.equal(app.prints, 1);
    assert.equal(app.timers.length, 0);
    assert.equal(app.listeners.get('beforeprint'), undefined);
});

test('a standalone app that prints: beforeprint fires, so no message', async () => {
    const app = runApp({ standalone: true, beforePrint: true });

    const result = app.page.rsipe.print.start();
    assert.equal(app.prints, 1);
    assert.equal(app.timers.length, 1);
    assert.equal(app.timers[0].milliseconds, 1000);
    app.timers[0].callback();

    assert.equal(await result, true);
    assert.deepEqual(app.listeners.get('beforeprint'), []);
});

test('a standalone app that ignores print: no event within a second gives false', async () => {
    const app = runApp({ standalone: true, beforePrint: false });

    const result = app.page.rsipe.print.start();
    assert.equal(app.prints, 1);
    app.timers[0].callback();

    assert.equal(await result, false);
    assert.deepEqual(app.listeners.get('beforeprint'), []);
});

test('a Safari tab on an iPhone (standalone false) never waits', async () => {
    const app = runApp({ standalone: false, beforePrint: false });

    assert.equal(await app.page.rsipe.print.start(), true);
    assert.equal(app.timers.length, 0);
});

// rsipe.zoomedIn() is not about printing: it shares this fake page, to keep one runApp.
test('the page counts as zoomed in above a scale of 1.01', () => {
    const { page } = runApp({});

    page.visualViewport = { scale: 1 };
    assert.equal(page.rsipe.zoomedIn(), false);
    page.visualViewport = { scale: 1.005 };
    assert.equal(page.rsipe.zoomedIn(), false);
    page.visualViewport = { scale: 1.5 };
    assert.equal(page.rsipe.zoomedIn(), true);
});

test('a browser without visualViewport is not zoomed in', () => {
    const { page } = runApp({});

    assert.equal(page.rsipe.zoomedIn(), false);
});
