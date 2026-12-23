// Tests the sheets in src/RSipe.Client/wwwroot/js/app.js: where the focus goes (rsipe.dialog.sheet), Escape in a field
// with suggestions, and the on-screen keyboard. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A closed dialog with what it holds: `autofocus` and `field` say which marked elements it has.
function runPage({ coarse = false, autofocus = false, field = true, scale = 1, height = 800 } = {}) {
    const focused = [];
    const listeners = [];
    const viewportListeners = {};
    const vars = new Map();
    const dialog = {
        open: false,
        dataset: {},
        showModal: () => { dialog.open = true; },
        focus: () => focused.push('dialog'),
        querySelector: selector => (selector === '[autofocus]' ? (autofocus ? {} : null)
            : field ? { focus: () => focused.push('field') } : null),
    };
    const style = { setProperty: (name, value) => vars.set(name, value), removeProperty: name => vars.delete(name) };
    const viewport = { scale, height, offsetTop: 0, addEventListener: (type, listener) => { viewportListeners[type] = listener; } };
    const { page } = runApp({
        document: {
            documentElement: { lang: '', dataset: {}, style },
            activeElement: null,
            getElementById: () => dialog,
            addEventListener: (type, listener, capture) => listeners.push({ type, listener, capture }),
        },
        globals: { visualViewport: viewport, innerHeight: 800, matchMedia: () => ({ matches: coarse, addEventListener() {} }) },
    });
    return { page, dialog, focused, listeners, vars, viewport, resize: () => viewportListeners.resize() };
}

test('with a mouse the marked field takes the focus', () => {
    const { page, dialog, focused } = runPage();

    page.rsipe.dialog.sheet('sheet');

    assert.equal(dialog.open, true);
    assert.deepEqual(focused, ['field']);
});

test('on a touch screen the sheet takes the focus, so no keyboard opens', () => {
    const { page, focused } = runPage({ coarse: true });

    page.rsipe.dialog.sheet('sheet');

    assert.deepEqual(focused, ['dialog']);
});

test('a sheet without a marked field takes the focus itself', () => {
    const { page, focused } = runPage({ field: false });

    page.rsipe.dialog.sheet('sheet');

    assert.deepEqual(focused, ['dialog']);
});

test('a button marked autofocus keeps the focus the browser gave it', () => {
    const { page, focused } = runPage({ autofocus: true });

    page.rsipe.dialog.sheet('sheet');

    assert.deepEqual(focused, []);
});

test('a sheet counts as gated only while the offline gate holds it', () => {
    const { page, dialog } = runPage();

    assert.equal(page.rsipe.dialog.gated('sheet'), false);
    dialog.dataset.gated = '';
    assert.equal(page.rsipe.dialog.gated('sheet'), true);
});

test('Escape in a field with an open list stays in the field, caught before the field closes the list', () => {
    const { listeners } = runPage();
    const press = expanded => {
        let prevented = false;
        const target = { closest: () => null, matches: selector => selector === '[role="combobox"][aria-expanded="true"]' && expanded };
        listeners.filter(entry => entry.type === 'keydown' && entry.capture === true)
            .forEach(entry => entry.listener({ key: 'Escape', target, preventDefault: () => { prevented = true; } }));
        return prevented;
    };

    assert.equal(press(true), true);
    assert.equal(press(false), false);
});

test('the keyboard is measured while open and forgotten when it closes', () => {
    const { vars, viewport, resize } = runPage({ height: 500 });

    resize();
    assert.deepEqual([...vars], [['--keyboard', '300px'], ['--visible', '500px']]);

    viewport.height = 800;
    resize();
    assert.deepEqual([...vars], []);
});

test('a pinched page is not taken for an open keyboard', () => {
    const { vars, resize } = runPage({ height: 400, scale: 2 });

    resize();

    assert.deepEqual([...vars], []);
});
