// Tests rsipe.gate of src/RSipe.Client/wwwroot/js/app.js, for Components/OfflineGate.razor: the focus in content that
// is hidden while offline goes to the reason and back, and a dialog in it closes. Needs only Node.
// From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A page with a focus: `hidden` marks an element inside a hidden part, `isConnected` one that is still in the page.
function runPage({ dialogs = [], title = null } = {}) {
    const body = { closest: () => null, isConnected: true };
    const document = {
        body,
        activeElement: body,
        querySelector: selector => (selector === 'h1[tabindex]' ? title : null),
        querySelectorAll: selector => (selector === '.offline-gate[hidden] dialog[open]' ? dialogs
            : selector === 'dialog[data-gated]' ? dialogs.filter(dialog => dialog.dataset?.gated !== undefined)
                : []),
    };
    const { page } = runApp({ document });
    const focused = [];
    const element = name => {
        const made = { name, hidden: false, isConnected: true };
        made.closest = () => (made.hidden ? made : null);
        made.focus = options => {
            // A hidden element takes no focus.
            if (made.hidden) return;
            focused.push([name, options.preventScroll]);
            page.document.activeElement = made;
        };
        return made;
    };
    return { page, body, element, focused };
}

test('the focus in hidden content goes to the reason, and back when the content shows again', () => {
    const { page, body, element, focused } = runPage();
    const field = element('field');
    const reason = element('reason');
    page.document.activeElement = field;

    field.hidden = true;
    page.rsipe.gate.hid(reason);
    field.hidden = false;
    page.document.activeElement = body;
    page.rsipe.gate.shown();

    assert.deepEqual(focused, [['reason', true], ['field', false]]);
});

test('a focus outside the hidden content stays', () => {
    const { page, element, focused } = runPage();
    page.document.activeElement = element('back-link');

    page.rsipe.gate.hid(element('reason'));
    page.rsipe.gate.shown();

    assert.deepEqual(focused, []);
});

test('the focus the user moved while offline is not taken back', () => {
    const { page, element, focused } = runPage();
    const field = element('field');
    page.document.activeElement = field;
    field.hidden = true;
    page.rsipe.gate.hid(element('reason'));

    field.hidden = false;
    page.document.activeElement = element('back-link');
    page.rsipe.gate.shown();

    assert.deepEqual(focused, [['reason', true]]);
});

test('an element that left the page gives the focus to the page title', () => {
    const titled = [];
    const { page, body, element } = runPage({ title: { focus: options => titled.push(options.preventScroll) } });
    const field = element('field');
    page.document.activeElement = field;
    field.hidden = true;
    page.rsipe.gate.hid(element('reason'));

    field.hidden = false;
    field.isConnected = false;
    page.document.activeElement = body;
    page.rsipe.gate.shown();

    assert.deepEqual(titled, [true]);
});

// Signed out on a gated page: the sign-in form has its own gate inside the page's, and shows again after it.
test('in a part inside another one the focus waits until the element shows', () => {
    const { page, body, element, focused } = runPage();
    const field = element('field');
    page.document.activeElement = field;
    field.hidden = true;
    page.rsipe.gate.hid(element('reason'));
    page.rsipe.gate.hid(element('inner reason'));

    page.document.activeElement = body;
    page.rsipe.gate.shown();
    field.hidden = false;
    page.rsipe.gate.shown();

    assert.deepEqual(focused.at(-1), ['field', false]);
});

// The Import page's link and photo panels have their own gate, also while the text tab is open.
test('a gate in a closed part leaves the focus alone', () => {
    const titled = [];
    const { page, element, focused } = runPage({ title: { focus: () => titled.push('title') } });
    const reason = element('reason');
    reason.hidden = true;

    page.rsipe.gate.hid(reason);
    page.rsipe.gate.shown();

    assert.deepEqual(focused, []);
    assert.deepEqual(titled, []);
});

test('a dialog in a hidden part closes', () => {
    let closed = 0;
    const { page, element } = runPage({ dialogs: [{ close: () => closed++ }] });

    page.rsipe.gate.hid(element('reason'));

    assert.equal(closed, 1);
});

test('a sheet in a hidden part closes, and opens again when the part shows', () => {
    const calls = [];
    let hidden = true;
    const sheet = {
        id: 'sheet',
        classList: { contains: name => name === 'sheet' },
        dataset: {},
        closest: () => (hidden ? sheet : null),
        close: () => calls.push('close'),
        showModal: () => calls.push('show'),
        // It opens as any sheet does: the sheet takes the focus, so no keyboard opens by itself.
        querySelector: () => null,
        focus: () => calls.push('focus'),
    };
    const { page, element } = runPage({ dialogs: [sheet] });
    page.document.getElementById = () => sheet;

    page.rsipe.gate.hid(element('reason'));
    page.rsipe.gate.shown();
    assert.deepEqual(calls, ['close']);

    hidden = false;
    page.rsipe.gate.shown();
    page.rsipe.gate.shown();

    assert.deepEqual(calls, ['close', 'show', 'focus']);
});
