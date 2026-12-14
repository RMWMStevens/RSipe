// Tests the error reports in src/RSipe.Client/wwwroot/js/app.js: it runs the real file in a fake
// browser, fires its error listeners and checks what it posts. Needs only Node. From the repo root:
// node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');

// Runs app.js once and returns the page, the posts it made and a way to fire a window event.
// dotNet stands in for Blazor's DotNet object; without it, .NET has not started. answer is the
// response of the API, and pathname the page's path.
function runApp({ dotNet, answer = { ok: true, status: 204 }, pathname = '/app/recipes' } = {}) {
    const noop = () => {};
    const listeners = {};
    const posts = [];
    const warnings = [];
    const page = vm.createContext({
        navigator: { language: 'en-US' },
        document: { documentElement: { lang: '', dataset: {} }, addEventListener: noop, querySelector: () => null },
        addEventListener: (type, listener) => (listeners[type] ??= []).push(listener),
        localStorage: { getItem: () => null, setItem: noop, removeItem: noop },
        location: {
            pathname,
            search: '?q=synthetic-query',
            hash: '#synthetic-hash',
            href: `https://rsipe.com${pathname}?q=synthetic-query#synthetic-hash`,
        },
        fetch: (url, init) => {
            posts.push({ url, method: init.method, body: JSON.parse(init.body) });
            return Promise.resolve(answer);
        },
        setTimeout,
        console: { ...console, warn: (...args) => warnings.push(args.join(' ')) },
    });
    page.window = page;
    if (dotNet) page.DotNet = dotNet;
    vm.runInContext(appScript, page, { filename: 'app.js' });

    // An Error made inside the page, so app.js's instanceof Error holds.
    const error = message => vm.runInContext(`new Error(${JSON.stringify(message)})`, page);
    const fire = (type, event) => listeners[type].forEach(listener => listener(event));
    return { page, posts, warnings, error, fire };
}

// Lets the report's promise chain run to its fetch.
const settle = () => new Promise(resolve => setTimeout(resolve, 10));

test('an uncaught error is posted once, without the query string or hash', async () => {
    const { posts, error, fire } = runApp();
    const thrown = error('Synthetic');

    fire('error', { error: thrown, message: thrown.message });
    fire('error', { error: thrown, message: thrown.message });
    await settle();

    assert.equal(posts.length, 1);
    assert.equal(posts[0].url, '/api/v1/client-errors');
    assert.equal(posts[0].method, 'POST');
    assert.equal(posts[0].body.kind, 'error');
    assert.equal(posts[0].body.message, 'Error: Synthetic');
    assert.ok(posts[0].body.stack.length > 0);
    assert.equal(posts[0].body.path, '/app/recipes');
    assert.equal(posts[0].body.version, null);
});

test('a rejected promise is posted as a rejection', async () => {
    const { posts, error, fire } = runApp();

    fire('unhandledrejection', { reason: error('Failed to start platform') });
    await settle();

    assert.equal(posts.length, 1);
    assert.equal(posts[0].body.kind, 'rejection');
    assert.equal(posts[0].body.message, 'Error: Failed to start platform');
});

test('a .NET error comes in through rsipe.errors.report', async () => {
    const { page, posts } = runApp();

    page.rsipe.errors.report('dotnet', 'Unhandled exception rendering component', 'System.Exception: Synthetic');
    await settle();

    assert.equal(posts[0].body.kind, 'dotnet');
    assert.equal(posts[0].body.stack, 'System.Exception: Synthetic');
});

test('at most 10 reports per start', async () => {
    const { posts, error, fire } = runApp();

    for (let i = 0; i < 12; i++) {
        fire('error', { error: error(`Synthetic ${i}`) });
    }
    await settle();

    assert.equal(posts.length, 10);
});

test('a long message and stack are cut before they are sent', async () => {
    const { page, posts } = runApp();

    page.rsipe.errors.report('dotnet', 'm'.repeat(5000), 's'.repeat(20000));
    await settle();

    assert.equal(posts[0].body.message.length, 1000);
    assert.equal(posts[0].body.stack.length, 8000);
});

test('the version comes from .NET when it runs', async () => {
    const calls = [];
    const dotNet = {
        invokeMethodAsync: (assembly, method) => {
            calls.push(`${assembly}.${method}`);
            return Promise.resolve('0.1.0+abc1234');
        },
    };
    const { page, posts } = runApp({ dotNet });

    page.rsipe.errors.report('dotnet', 'Synthetic', null);
    await settle();

    assert.deepEqual(calls, ['RSipe.Client.ClientVersion']);
    assert.equal(posts[0].body.version, '0.1.0+abc1234');
});

test('a .NET that does not answer within a second is reported without a version', async () => {
    const dotNet = { invokeMethodAsync: () => new Promise(() => {}) };
    const { page, posts } = runApp({ dotNet });

    page.rsipe.errors.report('dotnet', 'Synthetic', null);
    await new Promise(resolve => setTimeout(resolve, 1100));

    assert.equal(posts.length, 1);
    assert.equal(posts[0].body.version, null);
});

test('a long path is cut before it is sent', async () => {
    const { page, posts } = runApp({ pathname: `/app/${'p'.repeat(500)}` });

    page.rsipe.errors.report('dotnet', 'Synthetic', null);
    await settle();

    assert.equal(posts[0].body.path.length, 300);
});

test('a refused report only logs a warning, and later reports still go out', async () => {
    const { page, posts, warnings } = runApp({ answer: { ok: false, status: 429 } });

    page.rsipe.errors.report('dotnet', 'First', null);
    await settle();
    page.rsipe.errors.report('dotnet', 'Second', null);
    await settle();

    assert.equal(posts.length, 2);
    assert.equal(warnings.length, 2);
    assert.match(warnings[0], /answered 429/);
});
