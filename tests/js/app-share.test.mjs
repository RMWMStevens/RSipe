// Tests the share panel's browser calls in src/RSipe.Client/wwwroot/js/app.js (rsipe.share): it runs the
// real file in a fake browser. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp as runFakeApp } from './fake-app.mjs';

// Runs app.js once in a fake page. navigatorExtras goes on the navigator: share and clipboard.
// selected collects the ids of the fields the script selects.
function runApp(navigatorExtras) {
    const selected = [];
    const { page } = runFakeApp({
        navigator: { language: 'en', ...navigatorExtras },
        document: { title: 'RSipe', getElementById: id => ({ select: () => selected.push(id) }) },
        globals: { removeEventListener: () => {}, setTimeout: () => {} },
    });
    return { share: page.rsipe.share, selected };
}

const failure = name => Object.assign(new Error(name), { name });

test('Share is offered only where the browser has the Web Share API', () => {
    assert.equal(runApp({}).share.canShare(), false);
    assert.equal(runApp({ share: async () => {} }).share.canShare(), true);
});

test('send passes the title and the link to the share sheet', async () => {
    const calls = [];
    const { share } = runApp({ share: async data => calls.push(data) });

    assert.equal(await share.send('Chicken satay', 'https://rsipe.com/r/abc'), true);
    // The object comes from the fake page's realm, so compare its JSON.
    assert.equal(JSON.stringify(calls), JSON.stringify([{ title: 'Chicken satay', url: 'https://rsipe.com/r/abc' }]));
});

test('sendText passes the title and the text, and no link, to the share sheet', async () => {
    const calls = [];
    const { share } = runApp({ share: async data => calls.push(data) });

    assert.equal(await share.sendText('Shopping list', '3 onions\n500 g chicken breast'), true);
    assert.equal(JSON.stringify(calls), JSON.stringify([{ title: 'Shopping list', text: '3 onions\n500 g chicken breast' }]));
});

test('closing the text share sheet without a pick is no failure, another error is', async () => {
    const abort = runApp({ share: async () => { throw failure('AbortError'); } });
    const refused = runApp({ share: async () => { throw failure('NotAllowedError'); } });

    assert.equal(await abort.share.sendText('Shopping list', '3 onions'), true);
    assert.equal(await refused.share.sendText('Shopping list', '3 onions'), false);
});

test('closing the share sheet without a pick is no failure', async () => {
    const { share } = runApp({ share: async () => { throw failure('AbortError'); } });

    assert.equal(await share.send('Chicken satay', 'https://rsipe.com/r/abc'), true);
});

test('another error from the share sheet is a failure', async () => {
    const { share } = runApp({ share: async () => { throw failure('NotAllowedError'); } });

    assert.equal(await share.send('Chicken satay', 'https://rsipe.com/r/abc'), false);
});

test('copy puts the text on the clipboard and selects nothing', async () => {
    const written = [];
    const { share, selected } = runApp({ clipboard: { writeText: async text => written.push(text) } });

    assert.equal(await share.copy('https://rsipe.com/r/abc', 'share-link'), true);
    assert.deepEqual(written, ['https://rsipe.com/r/abc']);
    assert.deepEqual(selected, []);
});

test('paste returns the clipboard text, or null when the browser refuses', async () => {
    const allowed = runApp({ clipboard: { readText: async () => 'https://rsipe.com/r/abc' } });
    const refused = runApp({ clipboard: { readText: async () => { throw failure('NotAllowedError'); } } });

    assert.equal(await allowed.share.paste(), 'https://rsipe.com/r/abc');
    assert.equal(await refused.share.paste(), null);
});

test('select selects the text of the field with that id', () => {
    const { share, selected } = runApp({});

    share.select('shopping-text');

    assert.deepEqual(selected, ['shopping-text']);
});

test('when the clipboard refuses, copy selects the field for a copy by hand', async () => {
    const { share, selected } = runApp({ clipboard: { writeText: async () => { throw failure('NotAllowedError'); } } });

    assert.equal(await share.copy('https://rsipe.com/r/abc', 'share-link'), false);
    assert.deepEqual(selected, ['share-link']);
});
