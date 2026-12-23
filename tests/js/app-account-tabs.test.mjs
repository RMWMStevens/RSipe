// What app.js does when another tab signs in or out (docs/features/accounts.md): a tab of another member reloads and writes
// nothing more.
import test from 'node:test';
import assert from 'node:assert/strict';
import { runApp } from './fake-app.mjs';

const accountKey = 'rsipe.account';
const draftsKey = 'rsipe.drafts';
const ann = 'in\nMember\n7\nAnn';

// The app in a tab whose stored member is `account`, with the storage listeners and the reloads it made.
function tab(account) {
    const listeners = [];
    let reloads = 0;
    const app = runApp({
        stored: { [accountKey]: account, [draftsKey]: 'old' },
        globals: {
            addEventListener: (type, listener) => type === 'storage' && listeners.push(listener),
            location: { href: 'http://rsipe.test/app/', pathname: '/app/', reload: () => reloads++ },
        },
    });
    return {
        ...app,
        reloads: () => reloads,
        // Another tab wrote the account copy.
        otherTab(value, key = accountKey) {
            if (key === accountKey) {
                app.values.set(key, value);
            }
            listeners.forEach(listener => listener({ key, newValue: value }));
        },
    };
}

for (const [name, value] of [
    ['signs out', 'out'],
    ['starts to sign out', 'out-uncleared'],
    ['signs in as another member', 'in\nMember\n8\nBen'],
    ['turns the login off', 'off'],
]) {
    test(`a tab reloads when another tab ${name}, and writes nothing to the drafts`, () => {
        const page = tab(ann);

        page.otherTab(value);

        assert.equal(page.reloads(), 1);
        assert.equal(page.page.rsipe.storage.set(draftsKey, 'my typing'), false);
        assert.equal(page.values.get(draftsKey), 'old');
        assert.equal(page.reloads(), 1);
    });
}

test('a write reloads and keeps nothing, also before the storage event came', () => {
    const page = tab(ann);
    page.values.set(accountKey, 'out');

    assert.equal(page.page.rsipe.storage.set(draftsKey, 'my typing'), false);

    assert.equal(page.values.get(draftsKey), 'old');
    assert.equal(page.reloads(), 1);
});

test('a tab does not sign itself over the other tab', () => {
    const page = tab(ann);
    page.values.set(accountKey, 'in\nMember\n8\nBen');

    assert.equal(page.page.rsipe.storage.set(accountKey, 'out'), false);

    assert.equal(page.values.get(accountKey), 'in\nMember\n8\nBen');
});

for (const [name, value] of [
    ['a new name or role', 'in\nAdmin\n7\nAnnie'],
    ['an older copy without the id', 'in\nMember\nAnn'],
]) {
    test(`no reload for ${name} of the same member`, () => {
        const page = tab(ann);

        page.otherTab(value);

        assert.equal(page.reloads(), 0);
        assert.equal(page.page.rsipe.storage.set(draftsKey, 'my typing'), true);
    });
}

test('no reload when an older copy gets its id', () => {
    const page = tab('in\nMember\nAnn');

    page.otherTab(ann);

    assert.equal(page.reloads(), 0);
});

test('a tab that signs out itself keeps writing', () => {
    const page = tab(ann);

    assert.equal(page.page.rsipe.storage.set(accountKey, 'out-uncleared'), true);
    assert.equal(page.page.rsipe.storage.set(draftsKey, ''), true);
    assert.equal(page.reloads(), 0);
});

// The member who signs in there must not get what the next one signs into here without a clear.
test('a signed-out tab reloads when another tab signs in', () => {
    const page = tab('out');

    page.otherTab(ann);

    assert.equal(page.reloads(), 1);
    assert.equal(page.page.rsipe.storage.set(draftsKey, 'my typing'), false);
});

test('a signed-out tab keeps writing while nobody signs in', () => {
    const page = tab('out');

    page.otherTab('off');

    assert.equal(page.reloads(), 0);
    assert.equal(page.page.rsipe.storage.set(draftsKey, ''), true);
});

test('a tab that signs in itself does not reload', () => {
    const page = tab('out');

    assert.equal(page.page.rsipe.storage.set(accountKey, ann), true);
    assert.equal(page.page.rsipe.storage.set(draftsKey, ''), true);
    assert.equal(page.reloads(), 0);
});

test('a tab reloads when another tab clears the storage', () => {
    const page = tab(ann);
    page.values.delete(accountKey);

    page.otherTab(null, null);

    assert.equal(page.reloads(), 1);
});

test('closing the notifications closes each one, and waits for nothing without a service worker', async () => {
    const closed = [];
    const registration = { getNotifications: async () => [1, 2].map(number => ({ close: () => closed.push(number) })) };
    const { page } = runApp({ navigator: { language: 'en', serviceWorker: { getRegistration: async () => registration, addEventListener: () => {}, register: async () => registration } } });

    page.rsipe.closeNotifications();
    await new Promise(resolve => setImmediate(resolve));

    assert.deepEqual(closed, [1, 2]);
    assert.doesNotThrow(() => runApp().page.rsipe.closeNotifications());
});
