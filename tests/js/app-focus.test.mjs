// Where js/app.js puts the keyboard focus: on a page's title, after a control that takes itself off the page, and on the
// first wrong field after a refused save (docs/features/focus-and-long-press.md).
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A page as a list of elements. An element matches the selectors it lists, and a mutate() tells every observer.
function open() {
    const listeners = [];
    const observers = new Set();
    const elements = [];
    const body = {};
    const { page } = runApp({
        document: { body, activeElement: body, querySelectorAll: selector => elements.filter(element => element.matches(selector)) },
        globals: {
            Element: class {},
            MutationObserver: class {
                constructor(callback) { this.callback = callback; }
                observe() { observers.add(this); }
                disconnect() { observers.delete(this); }
            },
            addEventListener: (type, listener) => listeners.push({ type, listener }),
            removeEventListener: (type, listener) => {
                const at = listeners.findIndex(entry => entry.type === type && entry.listener === listener);
                if (at >= 0) {
                    listeners.splice(at, 1);
                }
            },
        },
    });
    const mutate = () => [...observers].forEach(observer => observer.callback());
    const fire = (type, target) => [...listeners].filter(entry => entry.type === type)
        .forEach(entry => entry.listener({ target, preventDefault() {}, stopPropagation() {} }));

    function element(selectors, { next, shown = true } = {}) {
        const made = {
            shown,
            isConnected: true,
            tabIndex: null,
            blurred: 0,
            dataset: next ? { focusNext: next } : {},
            matches: selector => selector.split(', ').some(part => selectors.includes(part)),
            closest: selector => (selector === '[data-focus-next]' && next ? made : null),
            contains: other => other === made,
            getClientRects: () => (made.shown ? [1] : []),
            hasAttribute: () => made.tabIndex !== null,
            focus: () => {
                page.document.activeElement = made;
                fire('focusin', made);
            },
            blur: () => {
                made.blurred++;
                page.document.activeElement = body;
            },
        };
        elements.push(made);
        return made;
    }

    // Takes an element off the page, as a render does: a focused one leaves the focus on the body.
    function remove(gone) {
        elements.splice(elements.indexOf(gone), 1);
        gone.isConnected = false;
        if (page.document.activeElement === gone) {
            page.document.activeElement = body;
        }
        mutate();
    }

    return { page, element, remove, mutate, fire, focused: () => page.document.activeElement, body, focus: page.rsipe.pageFocus };
}

test('a page that opens puts the focus on its title, also on one drawn later', () => {
    const app = open();
    const loading = app.element(['h1']);
    app.focus.open();
    assert.equal(app.focused(), loading);
    assert.equal(loading.tabIndex, -1);

    app.remove(loading);
    const title = app.element(['h1']);
    app.mutate();
    assert.equal(app.focused(), title);
});

test('the title leaves a focus alone that the user put somewhere else', () => {
    const app = open();
    app.focus.open();
    const field = app.element(['input']);
    field.focus();
    app.element(['h1']);
    app.mutate();
    assert.equal(app.focused(), field);
});

for (const input of ['keydown', 'pointerdown', 'click']) {
    test(`after a ${input} the title does not take the focus any more`, () => {
        const app = open();
        app.focus.open();
        app.fire(input, app.body);
        app.element(['h1']);
        app.mutate();
        assert.equal(app.focused(), app.body);
    });
}

test('a title that does not show is not focused', () => {
    const app = open();
    app.element(['h1'], { shown: false });
    const title = app.element(['h1']);
    app.focus.open();
    assert.equal(app.focused(), title);
});

test('only when nothing has the focus does a page that dropped its content take it', () => {
    const app = open();
    const field = app.element(['input']);
    app.element(['h1']);
    field.focus();
    app.focus.openIfLost();
    assert.equal(app.focused(), field);
});

test('a control that goes hands the focus to the one in its place, else the last one, else the title', () => {
    const app = open();
    const title = app.element(['h1']);
    const stop = () => app.element(['.stop'], { next: '.stop, h1' });
    const first = stop();
    const second = stop();
    const third = stop();

    second.focus();
    app.remove(second);
    assert.equal(app.focused(), third);

    app.remove(third);
    assert.equal(app.focused(), first);

    app.remove(first);
    assert.equal(app.focused(), title);
});

test('a control that goes waits for its target to be drawn', () => {
    const app = open();
    const pause = app.element(['.pause'], { next: '#stop' });
    pause.focus();
    app.remove(pause);
    assert.equal(app.focused(), app.body);

    const stop = app.element(['#stop']);
    app.mutate();
    assert.equal(app.focused(), stop);
});

test('a control that goes while the user is elsewhere moves nothing', () => {
    const app = open();
    const pause = app.element(['.pause'], { next: 'h1' });
    app.element(['h1']);
    const field = app.element(['input']);
    pause.focus();
    field.focus();
    app.remove(pause);
    assert.equal(app.focused(), field);
});

test('a tap elsewhere ends the wait', () => {
    const app = open();
    const pause = app.element(['.pause'], { next: '#stop' });
    pause.focus();
    app.fire('pointerdown', app.body);
    app.remove(pause);
    app.element(['#stop']);
    app.mutate();
    assert.equal(app.focused(), app.body);
});

test('a refused save focuses the first wrong field that shows, again on every press', () => {
    const app = open();
    app.element(['[aria-invalid="true"]:not([type="file"])'], { shown: false });
    const wrong = app.element(['[aria-invalid="true"]:not([type="file"])']);
    app.element(['.field-error']);

    app.focus.firstInvalid();
    assert.equal(app.focused(), wrong);
    assert.equal(wrong.blurred, 0);

    app.focus.firstInvalid();
    assert.equal(app.focused(), wrong);
    assert.equal(wrong.blurred, 1);
});

test('with a form named, only that form is looked at', () => {
    const app = open();
    app.element(['[aria-invalid="true"]:not([type="file"])']);
    const wrong = {
        getClientRects: () => [1],
        matches: () => false,
        focus: () => (app.page.document.activeElement = wrong),
    };
    app.page.document.querySelector = selector => (selector === '.row' ? { querySelectorAll: () => [wrong] } : null);

    app.focus.firstInvalid('.row');
    assert.equal(app.focused(), wrong);

    app.focus.firstInvalid('.gone');
    assert.equal(app.focused(), wrong);
});

test('with no marked field the first error message takes the focus', () => {
    const app = open();
    const message = app.element(['.field-error']);
    app.focus.firstInvalid();
    assert.equal(app.focused(), message);
    assert.equal(message.tabIndex, -1);
});
