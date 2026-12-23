// Tests the form of src/RSipe.App/wwwroot/js/join.js: it runs the real file with fake elements and checks what is
// sent and what the page shows. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const joinScript = fs.readFileSync(new URL('../../src/RSipe.App/wwwroot/js/join.js', import.meta.url), 'utf8');

function element(focused, id) {
    const attributes = {};
    const span = { textContent: '' };
    const listeners = {};
    return {
        id,
        value: '',
        textContent: '',
        hidden: ['join-sent', 'join-failed'].includes(id) || id.endsWith('-error'),
        validity: { valid: true },
        attributes,
        span,
        listeners,
        setAttribute: (name, value) => { attributes[name] = value; },
        removeAttribute: name => { delete attributes[name]; },
        querySelector: () => span,
        addEventListener: (name, listener) => { listeners[name] = listener; },
        focus: () => focused.push(id),
        scrollIntoView: () => focused.push(`scrolled to ${id}`),
    };
}

// Runs join.js once. "answer" is what fetch gives: a status and a body, or an error to throw.
function runJoin({ lang = 'en', hash = '', answer = { status: 202 } } = {}) {
    const elements = {};
    const focused = [];
    const sent = [];
    const page = vm.createContext({
        document: {
            documentElement: { lang, dataset: {} },
            getElementById: id => (elements[id] ??= element(focused, id)),
        },
        console: { ...console, warn() {} },
        location: { hash },
        fetch: async (url, options) => {
            sent.push({ url, ...options, body: JSON.parse(options.body) });
            if (answer instanceof Error) {
                throw answer;
            }
            return { status: answer.status, json: async () => answer.body };
        },
    });
    page.window = page;
    vm.runInContext(joinScript, page, { filename: 'join.js' });

    const at = id => page.document.getElementById(id);
    const fill = (name, email, note = '', knows = 'Sam') => {
        at('join-name').value = name;
        at('join-email').value = email;
        at('join-knows').value = knows;
        at('join-note').value = note;
    };
    const submit = async () => {
        at('join-form').listeners.submit({ preventDefault() {} });
        await new Promise(resolve => setImmediate(resolve));
    };
    const errorOf = id => (at(id).hidden ? '' : at(id).span.textContent);
    return { page, at, fill, submit, errorOf, focused, sent };
}

test('the script shows the section, and jumps to it for #join', () => {
    const { page, focused } = runJoin({ hash: '#join' });

    assert.equal(page.document.documentElement.dataset.join, '');
    assert.deepEqual(focused, ['scrolled to join']);
});

test('a request sends the fields and the page language, and the answer replaces the form', async () => {
    const { at, fill, submit, focused, sent } = runJoin({ lang: 'nl' });
    fill('Sanne', 'sanne@example.com', 'Hoi');

    await submit();

    assert.equal(sent.length, 1);
    assert.equal(sent[0].url, '/api/v1/join-requests');
    assert.equal(sent[0].headers['Content-Type'], 'application/json');
    assert.deepEqual(sent[0].body, { name: 'Sanne', email: 'sanne@example.com', knows: 'Sam', note: 'Hoi', language: 'nl', website: '' });
    assert.equal(at('join-ask').hidden, true);
    assert.equal(at('join-sent').hidden, false);
    assert.equal(at('join-sent-email').textContent, 'sanne@example.com');
    assert.deepEqual(focused, ['join-sent-title']);
});

test('the button is off while the request is on its way, and on again after it', async () => {
    const { at, fill, submit } = runJoin({ answer: { status: 500 } });
    fill('Sanne', 'sanne@example.com');

    const done = submit();
    assert.equal(at('join-send').attributes['aria-disabled'], 'true');

    await done;
    assert.equal(at('join-send').attributes['aria-disabled'], undefined);
});

test('an empty name and a wrong address are told before anything is sent, with the focus on the field', async () => {
    const { at, fill, submit, errorOf, focused, sent } = runJoin();
    fill(' ', 'sanne@example.com');

    await submit();

    assert.equal(errorOf('join-name-error'), 'Enter your name.');
    assert.equal(at('join-name').attributes['aria-invalid'], 'true');

    fill('Sanne', 'sanne@');
    at('join-email').validity.valid = false;
    await submit();

    assert.equal(errorOf('join-name-error'), '');
    assert.equal(at('join-name').attributes['aria-invalid'], undefined);
    assert.equal(errorOf('join-email-error'), 'Enter a valid email address.');
    assert.deepEqual(focused, ['join-name', 'join-email']);
    assert.equal(sent.length, 0);
});

test('an empty known name is told before anything is sent, with the focus on the field', async () => {
    const { at, fill, submit, errorOf, focused, sent } = runJoin();
    fill('Sanne', 'sanne@example.com', '', '');

    await submit();

    assert.equal(errorOf('join-knows-error'), 'Enter the full name of someone you know on RSipe.');
    assert.equal(at('join-knows').attributes['aria-invalid'], 'true');
    assert.deepEqual(focused, ['join-knows']);
    assert.equal(sent.length, 0);
});

test('a link the server refuses is named at its field, and the typed text stays', async () => {
    const answer = { status: 400, body: { field: 'note', kind: 'link', bit: 'bit.ly/x' } };
    const { at, fill, submit, errorOf, focused } = runJoin({ answer });
    fill('Sanne', 'sanne@example.com', 'bit.ly/x');

    await submit();

    assert.equal(errorOf('join-note-error'), 'Take the link "bit.ly/x" out of your message.');
    assert.equal(at('join-note').value, 'bit.ly/x');
    assert.deepEqual(focused, ['join-note']);
});

test('a link the server refuses in the known name is named at that field', async () => {
    const answer = { status: 400, body: { field: 'knows', kind: 'link', bit: 'bit.ly/x' } };
    const { at, fill, submit, errorOf, focused } = runJoin({ answer });
    fill('Sanne', 'sanne@example.com', '', 'bit.ly/x');

    await submit();

    assert.equal(errorOf('join-knows-error'), 'Take the link "bit.ly/x" out of the name of the person you know.');
    assert.equal(at('join-knows').value, 'bit.ly/x');
    assert.deepEqual(focused, ['join-knows']);
});

test('a link the server refuses in the known name is named at that field, in Dutch', async () => {
    const answer = { status: 400, body: { field: 'knows', kind: 'link', bit: 'bit.ly/x' } };
    const { at, fill, submit, errorOf, focused } = runJoin({ lang: 'nl', answer });
    fill('Sanne', 'sanne@example.com', '', 'bit.ly/x');

    await submit();

    assert.equal(errorOf('join-knows-error'), 'Haal de link "bit.ly/x" uit de naam van wie je kent.');
    assert.equal(at('join-knows').value, 'bit.ly/x');
    assert.deepEqual(focused, ['join-knows']);
});

for (const [name, answer, message] of [
    ['over the limit', { status: 429 }, 'Your request is not sent: there were too many requests today. Try again tomorrow.'],
    ['a server error', { status: 500 }, 'Your request is not sent. Check your internet connection, or try again later.'],
    ['no connection', new TypeError('fetch failed'), 'Your request is not sent. Check your internet connection, or try again later.'],
]) {
    test(`${name}: the form stays with the typed text and says what to do`, async () => {
        const { at, fill, submit, errorOf } = runJoin({ answer });
        fill('Sanne', 'sanne@example.com', 'Hi');

        await submit();

        assert.equal(errorOf('join-failed'), message);
        assert.equal(at('join-note').value, 'Hi');
        assert.equal(at('join-sent').hidden, true);
    });
}
