// The freezer reminder of this device (docs/features/freezer-reminders.md): the browser's push subscription and the
// time, sent to the server. An ES module, loaded on demand: by the Settings page (Services/ReminderScript.cs), and
// by app.js some seconds after a start when the reminder is on. tests/js/push.test.mjs tests it.

// The names in localStorage. The first holds the minute of the day of the reminder while it is on, else it is empty or
// absent; app.js and AccountStore use it too. The second is AccountStore's copy of who is signed in.
const storageKey = 'rsipe.reminder'; // secret-ok: the name of a localStorage entry
const accountKey = 'rsipe.account'; // secret-ok: the name of a localStorage entry
const keyPath = '/api/v1/push/key';
const subscriptionPath = '/api/v1/push/subscription';
// navigator.serviceWorker.ready never answers when the worker did not register.
const readyTimeoutMs = 10000;

function supported() {
    return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
}

function storedMinutes() {
    const text = window.rsipe.storage.get(storageKey);
    return text ? Number(text) : null;
}

function store(minutes) {
    window.rsipe.storage.set(storageKey, minutes === null ? '' : String(minutes));
}

async function registration() {
    let timer;
    const timeout = new Promise((_, reject) => {
        timer = setTimeout(() => reject(new Error('The service worker is not ready.')), readyTimeoutMs);
    });
    try {
        return await Promise.race([navigator.serviceWorker.ready, timeout]);
    } finally {
        clearTimeout(timer);
    }
}

function fromBase64Url(text) {
    return Uint8Array.from(atob(text.replaceAll('-', '+').replaceAll('_', '/')), character => character.charCodeAt(0));
}

function toBase64Url(buffer) {
    return btoa(String.fromCharCode(...new Uint8Array(buffer))).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

// The browser's subscription for the server's key: the one it has, or a new one. A subscription for another key
// (the server's database was restored) is dropped first, because the browser refuses a second key.
async function subscribe(publicKey) {
    const manager = (await registration()).pushManager;
    let subscription = await manager.getSubscription();
    const key = subscription?.options?.applicationServerKey;
    if (key && toBase64Url(key) !== publicKey) {
        await subscription.unsubscribe();
        subscription = null;
    }
    return subscription ?? await manager.subscribe({ userVisibleOnly: true, applicationServerKey: fromBase64Url(publicKey) });
}

// Sends the subscription, the time and the app's language to the server. Returns false when it could not.
async function save(minutes) {
    if (Notification.permission !== 'granted') {
        return false;
    }
    try {
        const answer = await fetch(keyPath);
        if (!answer.ok) {
            console.warn(`RSipe could not read the push key: the API answered ${answer.status}.`);
            return false;
        }
        const { endpoint, keys } = (await subscribe((await answer.json()).publicKey)).toJSON();
        const response = await fetch(subscriptionPath, {
            method: 'PUT',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ endpoint, p256dh: keys.p256dh, auth: keys.auth, minutes, language: window.rsipe.language() }),
        });
        if (!response.ok) {
            console.warn(`RSipe could not save the reminder: the API answered ${response.status}.`);
        }
        return response.ok;
    } catch (error) {
        console.warn('RSipe could not save the reminder.', error);
        return false;
    }
}

// For the Settings page: 'unsupported', 'denied', 'off', 'on:{minutes}', or 'failed:{minutes}' when the reminder is on
// but could not be renewed. A reminder that is on is renewed, so the server has the current language.
export async function state() {
    if (!supported()) {
        return 'unsupported';
    }
    if (Notification.permission === 'denied') {
        return 'denied';
    }
    const minutes = storedMinutes();
    if (minutes === null || Notification.permission !== 'granted') {
        return 'off';
    }
    return await save(minutes) ? `on:${minutes}` : `failed:${minutes}`;
}

// Called from a tap, and asks for the permission first: a browser asks only while the tap counts.
// Returns 'on', 'off' (the question was closed), 'denied' or 'failed'.
export async function turnOn(minutes) {
    const permission = await Notification.requestPermission();
    if (permission !== 'granted') {
        return permission === 'denied' ? 'denied' : 'off';
    }
    if (!await save(minutes)) {
        return 'failed';
    }
    store(minutes);
    return 'on';
}

// A new time for a reminder that is on: 'on', or 'failed' with the old time kept.
export async function setTime(minutes) {
    if (!await save(minutes)) {
        return 'failed';
    }
    store(minutes);
    return 'on';
}

// Removes the subscription at the server and in the browser. One of the two is enough for the pushes to stop: the
// server deletes a subscription that the push service dropped. Returns 'off', or 'failed' when both failed.
export async function turnOff() {
    const minutes = storedMinutes();
    store(null);
    let removed = false;
    try {
        removed = (await fetch(subscriptionPath, { method: 'DELETE' })).ok;
    } catch (error) {
        console.warn('RSipe could not remove the reminder at the server.', error);
    }
    try {
        const subscription = await (await registration()).pushManager.getSubscription();
        removed = (await subscription?.unsubscribe()) || removed;
    } catch (error) {
        console.warn('RSipe could not remove the push subscription.', error);
    }
    if (!removed) {
        store(minutes);
        return 'failed';
    }
    return 'off';
}

// After a start, for a signed-in member with the reminder on: sends it again, so a subscription the server or the
// browser lost comes back, and a new session keeps it.
export async function refresh() {
    const minutes = storedMinutes();
    if (minutes !== null && supported() && window.rsipe.storage.get(accountKey)?.startsWith('in\n')) {
        await save(minutes);
    }
}
