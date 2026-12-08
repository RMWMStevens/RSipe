// Tests src/RSipe.Client/wwwroot/js/step-insert.js, the browser side of the ingredient bar in the
// recipe editor: where a tapped name goes into a step. It runs the real file with fakes for the
// browser. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/step-insert.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const { create, insertName } = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);

// A step field: a textarea with the cursor and the calls the script makes on it.
function field({ value = '', start = value.length, end = start, maxLength = -1, connected = true } = {}) {
    return {
        value,
        selectionStart: start,
        selectionEnd: end,
        maxLength,
        isConnected: connected,
        events: [],
        focused: 0,
        matches: selector => selector === 'textarea[data-step-text]',
        dispatchEvent(event) { this.events.push(event); },
        focus() { this.focused++; },
        setSelectionRange(from, to) { this.selectionStart = from; this.selectionEnd = to; },
    };
}

function fakeBrowser(fields = {}, active = null) {
    const listeners = [];
    const document = {
        activeElement: active,
        addEventListener: (type, listener) => { if (type === 'focusin') listeners.push(listener); },
        removeEventListener: (type, listener) => { const at = listeners.indexOf(listener); if (at >= 0) listeners.splice(at, 1); },
        getElementById: id => fields[id] ?? null,
    };
    class FakeEvent {
        constructor(type, options) { this.type = type; this.bubbles = options?.bubbles; }
    }
    return { env: { document, Event: FakeEvent }, focus: element => listeners.forEach(listener => listener({ target: element })), listeners };
}

test('insertName: in the middle of a word group, with a space on both sides when needed', () => {
    assert.deepEqual(insertName('Snijd en bak', 5, 5, 'ui'), { value: 'Snijd ui en bak', caret: 8 });
    assert.deepEqual(insertName('Snijd en bak', 8, 8, 'ui'), { value: 'Snijd en ui bak', caret: 11 });
});

test('insertName: no extra space next to a space, at the start or at the end', () => {
    assert.deepEqual(insertName('', 0, 0, 'ui'), { value: 'ui', caret: 2 });
    assert.deepEqual(insertName('Snijd ', 6, 6, 'ui'), { value: 'Snijd ui', caret: 8 });
    assert.deepEqual(insertName('Snijd de ', 9, 9, 'ui'), { value: 'Snijd de ui', caret: 11 });
    assert.deepEqual(insertName(' en bak', 0, 0, 'ui'), { value: 'ui en bak', caret: 2 });
});

test('insertName: a space before the name when it follows a letter, and none after a bracket', () => {
    assert.deepEqual(insertName('Snijd', 5, 5, 'ui'), { value: 'Snijd ui', caret: 8 });
    assert.deepEqual(insertName('Snijd (', 7, 7, 'ui'), { value: 'Snijd (ui', caret: 9 });
});

test('insertName: no space before punctuation that follows, a space before a word', () => {
    assert.deepEqual(insertName('Snijd, bak', 5, 5, 'ui'), { value: 'Snijd ui, bak', caret: 8 });
    assert.deepEqual(insertName('Snijd bak', 6, 6, 'ui'), { value: 'Snijd ui bak', caret: 8 });
});

test('insertName: a selection is replaced', () => {
    assert.deepEqual(insertName('Snijd iets fijn', 6, 10, 'ui'), { value: 'Snijd ui fijn', caret: 8 });
});

test('insertName: letters with accents and digits count as part of a word', () => {
    assert.equal(insertName('élan', 0, 0, 'ui').value, 'ui élan');
    assert.equal(insertName('2 min', 0, 0, 'ui').value, 'ui 2 min');
});

test('insert: puts the name at the cursor of the field that last had the focus and keeps the focus there', () => {
    const first = field({ value: 'Snijd de fijn', start: 9 });
    const browser = fakeBrowser();
    const script = create(browser.env);
    script.init();
    browser.focus(first);

    assert.equal(script.insert('ui', 'step-9'), 'ok');

    assert.equal(first.value, 'Snijd de ui fijn');
    assert.equal(first.selectionStart, 'Snijd de ui'.length);
    assert.equal(first.selectionEnd, first.selectionStart);
    assert.equal(first.focused, 1);
    assert.deepEqual(first.events.map(event => [event.type, event.bubbles]), [['input', true]]);
});

test('insert: follows the focus from one field to another', () => {
    const first = field({ value: 'Een' });
    const second = field({ value: 'Twee', start: 0 });
    const browser = fakeBrowser();
    const script = create(browser.env);
    script.init();
    browser.focus(first);
    browser.focus(second);

    script.insert('ui', 'step-9');

    assert.equal(first.value, 'Een');
    assert.equal(second.value, 'ui Twee');
});

test('insert: a field that has the focus already when the script starts counts', () => {
    const active = field({ value: 'Bak', start: 3 });
    const script = create(fakeBrowser({}, active).env);
    script.init();

    script.insert('ui', 'step-9');

    assert.equal(active.value, 'Bak ui');
});

test('insert: other elements that take the focus do not count', () => {
    const first = field({ value: 'Bak', start: 3 });
    const button = { matches: () => false, isConnected: true };
    const browser = fakeBrowser();
    const script = create(browser.env);
    script.init();
    browser.focus(first);
    browser.focus(button);

    script.insert('ui', 'step-9');

    assert.equal(first.value, 'Bak ui');
});

test('insert: without a focused field, goes to the end of the fallback field', () => {
    const last = field({ value: 'Bak de kip.', start: 0 });
    const script = create(fakeBrowser({ 'step-9': last }).env);
    script.init();

    assert.equal(script.insert('ui', 'step-9'), 'ok');

    assert.equal(last.value, 'Bak de kip. ui');
    assert.equal(last.selectionStart, last.value.length);
    assert.equal(last.focused, 1);
});

test('insert: a focused field that left the page falls back to the end of the fallback field', () => {
    const gone = field({ value: 'Weg', connected: false });
    const last = field({ value: 'Laatste' });
    const browser = fakeBrowser({ 'step-9': last });
    const script = create(browser.env);
    script.init();
    browser.focus(gone);

    script.insert('ui', 'step-9');

    assert.equal(gone.value, 'Weg');
    assert.equal(last.value, 'Laatste ui');
});

test('insert: no field at all gives none, and changes nothing', () => {
    const script = create(fakeBrowser().env);
    script.init();

    assert.equal(script.insert('ui', 'step-9'), 'none');
});

test('insert: a field without room for the name stays as it is', () => {
    const full = field({ value: 'abcdefghij', maxLength: 11 });
    const browser = fakeBrowser();
    const script = create(browser.env);
    script.init();
    browser.focus(full);

    assert.equal(script.insert('ui', 'step-9'), 'full');

    assert.equal(full.value, 'abcdefghij');
    assert.deepEqual(full.events, []);
});

test('dispose: stops tracking the focus', () => {
    const first = field({ value: 'Bak', start: 3 });
    const browser = fakeBrowser();
    const script = create(browser.env);
    script.init();
    browser.focus(first);
    script.dispose();

    assert.equal(browser.listeners.length, 0);
    assert.equal(script.insert('ui', 'step-9'), 'none');
});
