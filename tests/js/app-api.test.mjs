// Tests rsipe.api of src/RSipe.Client/wwwroot/js/app.js, which sends the API calls of .NET (Services/BrowserFetch.cs):
// the request it makes, the reply it hands back, a stop, and that nothing of a call stays behind. Needs only Node.
// From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// Runs app.js with a fake fetch, which records each request and answers with `respond`.
function runPage(respond) {
    const requests = [];
    const { page } = runApp({
        globals: {
            AbortController,
            fetch: (path, options) => {
                requests.push({ path, ...options });
                return respond(options);
            },
        },
    });
    return { api: page.rsipe.api, requests };
}

const reply = (status, headers = {}, body = '') => Promise.resolve({
    status,
    headers: { get: name => headers[name] ?? null },
    text: () => Promise.resolve(body),
});

// Never answers: it fails only when the call is stopped.
const silent = options => new Promise((resolve, reject) => {
    options.signal.addEventListener('abort', () => reject(new Error('aborted')));
});

test('a call with a body sends it as JSON', async () => {
    const { api, requests } = runPage(() => reply(200));

    await api.send(1, 'POST', '/api/v1/groups', '{"name":"Home"}');

    const [{ path, method, body, headers }] = requests;
    assert.deepEqual(
        { path, method, body, headers: { ...headers } },
        { path: '/api/v1/groups', method: 'POST', body: '{"name":"Home"}', headers: { 'Content-Type': 'application/json; charset=utf-8' } });
});

test('a call without a body has no content type', async () => {
    const { api, requests } = runPage(() => reply(200));

    await api.send(1, 'DELETE', '/api/v1/groups/3', null);

    assert.equal(requests[0].body, null);
    assert.deepEqual({ ...requests[0].headers }, {});
});

test('the reply holds the status, the content type, the Retry-After and the whole body', async () => {
    const { api } = runPage(() => reply(429, { 'Content-Type': 'application/json; charset=utf-8', 'Retry-After': '30' }, '{\n "a": 1\n}'));

    assert.equal(await api.send(1, 'GET', '/api/v1/me', null), '429\napplication/json; charset=utf-8\n30\n\n{\n "a": 1\n}');
});

test('the reply holds the corrections header on a line of its own', async () => {
    const { api } = runPage(() => reply(200, { 'X-RSipe-Corrected': '%5B%5D' }, '[]'));

    assert.equal(await api.send(1, 'GET', '/api/v1/recipes?q=seop', null), '200\n\n\n%5B%5D\n[]');
});

test('a reply without the headers leaves their lines empty', async () => {
    const { api } = runPage(() => reply(204));

    assert.equal(await api.send(1, 'GET', '/api/v1/me', null), '204\n\n\n\n');
});

test('a stop ends that request only', async () => {
    const { api, requests } = runPage(silent);
    const first = api.send(1, 'GET', '/first', null);
    api.send(2, 'GET', '/second', null);

    api.stop(1);

    await assert.rejects(first, /aborted/);
    assert.deepEqual(requests.map(request => request.signal.aborted), [true, false]);
});

test('a stop also ends a call whose headers came and whose body stalls', async () => {
    let bodyAskedFor;
    const reading = new Promise(resolve => { bodyAskedFor = resolve; });
    const { api, requests } = runPage(options => Promise.resolve({
        status: 200,
        headers: { get: () => null },
        text: () => {
            bodyAskedFor();
            return silent(options);
        },
    }));
    const call = api.send(1, 'GET', '/first', null);
    await reading;

    api.stop(1);

    assert.equal(requests[0].signal.aborted, true);
    await assert.rejects(call, /aborted/);
});

test('a call that is over, or failed, leaves nothing that a stop could reach', async () => {
    const answered = runPage(() => reply(200));
    await answered.api.send(1, 'GET', '/first', null);
    answered.api.stop(1);
    assert.equal(answered.requests[0].signal.aborted, false);

    const failed = runPage(() => Promise.reject(new Error('offline')));
    await assert.rejects(failed.api.send(1, 'GET', '/first', null), /offline/);
    failed.api.stop(1);
    assert.equal(failed.requests[0].signal.aborted, false);
});
