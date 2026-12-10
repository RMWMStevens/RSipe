// Tests the share panel's browser calls in src/RSipe.Client/wwwroot/js/app.js (rsipe.share): it runs the
// real file in a fake browser. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');

// Runs app.js once in a fake page. navigatorExtras adds navigator.share and navigator.clipboard.
// selected collects the ids of the fields the script selects.
function runApp(navigatorExtras) {
    const noop = () => {};
    const selected = [];
    const page = vm.createContext({
        navigator: { language: 'en', ...navigatorExtras },
        document: {
            title: 'RSipe',
            documentElement: { lang: '', dataset: {} },
            addEventListener: noop,
            querySelector: () => null,
            getElementById: id => ({ select: () => selected.push(id) }),
        },
        addEventListener: noop,
        removeEventListener: noop,
        setTimeout: noop,
        localStorage: { getItem: () => null, setItem: noop, removeItem: noop },
        console: { ...console, warn: noop },
    });
    page.window = page;
    vm.runInContext(appScript, page, { filename: 'app.js' });
    return { share: page.rsipe.share, selected };
}

const failure = name => Object.assign(new Error(name), { name });

test('Share… is offered only where the browser has the Web Share API', () => {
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
