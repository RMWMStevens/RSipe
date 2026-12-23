// Tests src/RSipe.Client/wwwroot/js/push.js, the browser side of the freezer reminder and the invitation notices. It runs the real file with
// fakes for the browser; the permission question and a real push are checked in the browser
// (docs/features/freezer-reminders.md). Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/push.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const push = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);

const serverKey = Buffer.from([4, 1, 2, 3]).toString('base64url');

// Sets up the browser globals the module reads, and returns what it did.
function browser({ permission = 'granted', answer = 'granted', stored = {}, subscribedKey = null, putStatus = 204, deleteStatus = 204, online = true } = {}) {
    const values = new Map(Object.entries(stored));
    const did = { calls: [], subscribed: 0, unsubscribed: 0, asked: 0 };
    const subscription = key => ({
        options: { applicationServerKey: Buffer.from(key, 'base64url') },
        toJSON: () => ({ endpoint: 'https://fcm.googleapis.com/fcm/send/synthetic', keys: { p256dh: 'p', auth: 'a' } }),
        unsubscribe: async () => {
            did.unsubscribed++;
            current = null;
            return true;
        },
    });
    let current = subscribedKey ? subscription(subscribedKey) : null;
    const pushManager = {
        getSubscription: async () => current,
        subscribe: async options => {
            assert.equal(options.userVisibleOnly, true);
            did.subscribed++;
            current = subscription(Buffer.from(options.applicationServerKey).toString('base64url'));
            return current;
        },
    };
    const globals = {
        navigator: { serviceWorker: { ready: Promise.resolve({ pushManager }) } },
        Notification: {
            permission,
            requestPermission: async () => {
                did.asked++;
                globalThis.Notification.permission = answer;
                return answer;
            },
        },
        window: {
            PushManager: {},
            Notification: {},
            rsipe: { language: () => 'nl', storage: { get: key => values.get(key) ?? null, set: (key, value) => values.set(key, value) } },
        },
        fetch: async (path, options = {}) => {
            const method = options.method ?? 'GET';
            did.calls.push({ method, path, body: options.body && JSON.parse(options.body) });
            if (!online) {
                throw new TypeError('Failed to fetch');
            }
            if (method === 'GET') {
                return { ok: true, status: 200, json: async () => ({ publicKey: serverKey }) };
            }
            const status = method === 'PUT' ? putStatus : deleteStatus;
            return { ok: status < 300, status };
        },
        console: { ...console, warn: () => {} },
    };
    for (const [name, value] of Object.entries(globals)) {
        Object.defineProperty(globalThis, name, { value, configurable: true, writable: true });
    }
    return { did, values };
}

test('a browser without push says so', async () => {
    browser();
    delete globalThis.window.PushManager;

    assert.equal(await push.state(), 'unsupported');
});

test('turning on asks first, subscribes with the server key and sends the time and the language', async () => {
    const { did, values } = browser({ permission: 'default' });

    assert.equal(await push.turnOn(1200), 'on');

    assert.equal(did.asked, 1);
    assert.equal(did.subscribed, 1);
    assert.equal(values.get('rsipe.reminder'), '1200');
    assert.deepEqual(did.calls.map(call => `${call.method} ${call.path}`), ['GET /api/v1/push/key', 'PUT /api/v1/push/subscription']);
    assert.deepEqual(did.calls[1].body, {
        endpoint: 'https://fcm.googleapis.com/fcm/send/synthetic', p256dh: 'p', auth: 'a', minutes: 1200, invites: false, joinRequests: false, language: 'nl',
    });
});

test('the invitation notices are saved with no reminder time, and the reminder stays off', async () => {
    const { did, values } = browser({ permission: 'default' });

    assert.equal(await push.turnInvitesOn(), 'on');

    assert.equal(did.asked, 1);
    assert.equal(values.get('rsipe.invites'), '1');
    assert.equal(values.get('rsipe.reminder'), undefined);
    assert.equal(did.calls[1].method, 'PUT');
    assert.deepEqual(did.calls[1].body, {
        endpoint: 'https://fcm.googleapis.com/fcm/send/synthetic', p256dh: 'p', auth: 'a', minutes: null, invites: true, joinRequests: false, language: 'nl',
    });
    assert.equal(await push.state(), 'off');
    assert.equal(await push.invitesState(), 'on');
});

test('the two boxes keep the subscription for each other', async () => {
    const { did, values } = browser({ stored: { 'rsipe.reminder': '1200' }, subscribedKey: serverKey });

    // Invitation notices on beside the reminder: one subscription, both purposes.
    assert.equal(await push.turnInvitesOn(), 'on');
    assert.deepEqual([did.calls[1].body.minutes, did.calls[1].body.invites], [1200, true]);

    // The reminder off: the subscription stays, for the invitations.
    did.calls.length = 0;
    assert.equal(await push.turnOff(), 'off');
    assert.deepEqual(did.calls.map(call => call.method), ['GET', 'PUT']);
    assert.deepEqual([did.calls[1].body.minutes, did.calls[1].body.invites], [null, true]);
    assert.equal(did.unsubscribed, 0);
    assert.equal(values.get('rsipe.reminder'), '');

    // The reminder back on keeps the invitations on.
    did.calls.length = 0;
    assert.equal(await push.turnOn(1230), 'on');
    assert.deepEqual([did.calls[1].body.minutes, did.calls[1].body.invites], [1230, true]);

    // The invitations off: the subscription stays, for the reminder.
    did.calls.length = 0;
    assert.equal(await push.turnInvitesOff(), 'off');
    assert.deepEqual([did.calls[1].body.minutes, did.calls[1].body.invites], [1230, false]);
    assert.equal(did.unsubscribed, 0);
    assert.equal(values.get('rsipe.invites'), '');
});

test('the subscription is removed only when both are off', async () => {
    const { did, values } = browser({ stored: { 'rsipe.invites': '1' }, subscribedKey: serverKey });

    assert.equal(await push.turnInvitesOff(), 'off');

    assert.equal(did.calls[0].method, 'DELETE');
    assert.equal(did.unsubscribed, 1);
    assert.equal(values.get('rsipe.invites'), '');
});

test('the join request notices are saved and keep the subscription on their own', async () => {
    const { did, values } = browser({ stored: { 'rsipe.invites': '1' }, subscribedKey: serverKey });

    assert.equal(await push.turnRequestsOn(), 'on');
    assert.deepEqual([did.calls[1].body.invites, did.calls[1].body.joinRequests], [true, true]);
    assert.equal(values.get('rsipe.requests'), '1');

    did.calls.length = 0;
    assert.equal(await push.turnInvitesOff(), 'off');
    assert.deepEqual([did.calls[1].body.invites, did.calls[1].body.joinRequests], [false, true]);
    assert.equal(did.unsubscribed, 0);
    assert.equal(await push.requestsState(), 'on');

    did.calls.length = 0;
    assert.equal(await push.turnRequestsOff(), 'off');
    assert.equal(did.calls[0].method, 'DELETE');
    assert.equal(did.unsubscribed, 1);
    assert.equal(values.get('rsipe.requests'), '');
});

test('turning the invitation notices off that removes nothing keeps them on', async () => {
    const { values } = browser({ stored: { 'rsipe.invites': '1' }, deleteStatus: 500 });

    assert.equal(await push.turnInvitesOff(), 'failed');
    assert.equal(values.get('rsipe.invites'), '1');
});

for (const [answer, result] of [['denied', 'denied'], ['default', 'off']]) {
    test(`a permission answer of ${answer} turns the invitation notices off`, async () => {
        const { did, values } = browser({ permission: 'default', answer });

        assert.equal(await push.turnInvitesOn(), result);

        assert.equal(did.calls.length, 0);
        assert.equal(values.get('rsipe.invites'), undefined);
    });
}

test('the state of both boxes sends one renewal', async () => {
    const { did } = browser({ stored: { 'rsipe.reminder': '1200', 'rsipe.invites': '1' }, subscribedKey: serverKey });

    const states = await Promise.all([push.state(), push.invitesState()]);

    assert.deepEqual(states, ['on:1200', 'on']);
    assert.equal(did.calls.filter(call => call.method === 'PUT').length, 1);
});

test('the invitation notices are denied when the browser blocks notifications, and failed when the renewal fails', async () => {
    browser({ permission: 'denied', stored: { 'rsipe.invites': '1' } });
    assert.equal(await push.invitesState(), 'denied');

    browser({ stored: { 'rsipe.invites': '1' }, putStatus: 500 });
    assert.equal(await push.invitesState(), 'failed');
});

for (const [answer, result] of [['denied', 'denied'], ['default', 'off']]) {
    test(`a permission answer of ${answer} turns nothing on`, async () => {
        const { did, values } = browser({ permission: 'default', answer });

        assert.equal(await push.turnOn(1200), result);

        assert.equal(did.calls.length, 0);
        assert.equal(values.get('rsipe.reminder'), undefined);
    });
}

test('a server that refuses the subscription leaves the reminder off', async () => {
    const { values } = browser({ putStatus: 400 });

    assert.equal(await push.turnOn(1200), 'failed');
    assert.equal(values.get('rsipe.reminder'), undefined);
});

test('a new time that could not be saved keeps the old one', async () => {
    const { values } = browser({ stored: { 'rsipe.reminder': '1200' }, online: false });

    assert.equal(await push.setTime(1215), 'failed');
    assert.equal(values.get('rsipe.reminder'), '1200');
});

test('the state renews a reminder that is on, and keeps the subscription for the same key', async () => {
    const { did } = browser({ stored: { 'rsipe.reminder': '1215' }, subscribedKey: serverKey });

    assert.equal(await push.state(), 'on:1215');

    assert.equal(did.subscribed, 0);
    assert.equal(did.calls[1].method, 'PUT');
});

test('a subscription for another server key is made again', async () => {
    const { did } = browser({ stored: { 'rsipe.reminder': '1200' }, subscribedKey: Buffer.from([4, 9]).toString('base64url') });

    assert.equal(await push.state(), 'on:1200');

    assert.equal(did.unsubscribed, 1);
    assert.equal(did.subscribed, 1);
});

test('the state is off with no time stored, and denied when the browser blocks notifications', async () => {
    browser();
    assert.equal(await push.state(), 'off');

    browser({ permission: 'denied', stored: { 'rsipe.reminder': '1200' } });
    assert.equal(await push.state(), 'denied');
});

test('turning off removes the subscription at the server and in the browser', async () => {
    const { did, values } = browser({ stored: { 'rsipe.reminder': '1200' }, subscribedKey: serverKey });

    assert.equal(await push.turnOff(), 'off');

    assert.equal(did.calls[0].method, 'DELETE');
    assert.equal(did.unsubscribed, 1);
    assert.equal(values.get('rsipe.reminder'), '');
});

test('turning off without a connection still drops the browser subscription', async () => {
    const { did } = browser({ stored: { 'rsipe.reminder': '1200' }, subscribedKey: serverKey, online: false });

    assert.equal(await push.turnOff(), 'off');
    assert.equal(did.unsubscribed, 1);
});

test('turning off that removes nothing keeps the reminder on', async () => {
    const { values } = browser({ stored: { 'rsipe.reminder': '1200' }, deleteStatus: 500 });

    assert.equal(await push.turnOff(), 'failed');
    assert.equal(values.get('rsipe.reminder'), '1200');
});

test('two boxes turned off at the same time change the subscription one after the other', async () => {
    const { did, values } = browser({ stored: { 'rsipe.reminder': '1200', 'rsipe.invites': '1' }, subscribedKey: serverKey });

    assert.deepEqual(await Promise.all([push.turnOff(), push.turnInvitesOff()]), ['off', 'off']);

    // The second change sees what the first one stored, so the last thing sent removes the subscription.
    assert.deepEqual(did.calls.map(call => call.method), ['GET', 'PUT', 'DELETE']);
    assert.equal(did.unsubscribed, 1);
    assert.deepEqual([values.get('rsipe.reminder'), values.get('rsipe.invites')], ['', '']);
});

test('the renewal after a start sends only for a signed-in member', async () => {
    const signedOut = browser({ stored: { 'rsipe.reminder': '1200', 'rsipe.account': 'out' } });
    await push.refresh();
    assert.equal(signedOut.did.calls.length, 0);

    const signedIn = browser({ stored: { 'rsipe.reminder': '1200', 'rsipe.account': 'in\nMia' } });
    await push.refresh();
    assert.equal(signedIn.did.calls[1].method, 'PUT');

    const invitesOnly = browser({ stored: { 'rsipe.invites': '1', 'rsipe.account': 'in\nMia' } });
    await push.refresh();
    assert.deepEqual([invitesOnly.did.calls[1].body.minutes, invitesOnly.did.calls[1].body.invites], [null, true]);
});
