// The push of this device (docs/features/freezer-reminders.md): the browser's push subscription, with the freezer
// reminder's time, whether to notify of group invitations and whether to notify the admin of requests to join, sent to
// the server. One subscription serves all three: it is removed only when all are off. An ES module, loaded on demand: by
// the Settings page (Services/ReminderScript.cs), and by app.js some seconds after a start when one is on.
// tests/js/push.test.mjs tests it.

// The names in localStorage. The first holds the minute of the day of the reminder while it is on, else it is empty or
// absent; the second and third hold "1" while the invitation notices or the join request notices are on, else they are
// empty or absent; app.js and AccountStore use all three. The fourth is AccountStore's copy of who is signed in.
const storageKey = 'rsipe.reminder'; // secret-ok: the name of a localStorage entry
const invitesKey = 'rsipe.invites'; // secret-ok: the name of a localStorage entry
const requestsKey = 'rsipe.requests'; // secret-ok: the name of a localStorage entry
const accountKey = 'rsipe.account'; // secret-ok: the name of a localStorage entry
const keyPath = '/api/v1/push/key';
const subscriptionPath = '/api/v1/push/subscription';
// navigator.serviceWorker.ready never answers when the worker did not register.
const readyTimeoutMs = 10000;

function supported() {
    return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
}

// What this device wants: the reminder's minute (null: no reminder), and the two kinds of notices.
function stored() {
    const minutes = window.rsipe.storage.get(storageKey);
    return {
        minutes: minutes ? Number(minutes) : null,
        invites: window.rsipe.storage.get(invitesKey) === '1',
        joinRequests: window.rsipe.storage.get(requestsKey) === '1',
    };
}

// Stores what "changes" holds, and leaves the rest.
function store(changes) {
    if ('minutes' in changes) {
        window.rsipe.storage.set(storageKey, changes.minutes === null ? '' : String(changes.minutes));
    }
    if ('invites' in changes) {
        window.rsipe.storage.set(invitesKey, changes.invites ? '1' : '');
    }
    if ('joinRequests' in changes) {
        window.rsipe.storage.set(requestsKey, changes.joinRequests ? '1' : '');
    }
}

// A device that wants nothing has no subscription.
function wantsPush({ minutes, invites, joinRequests }) {
    return minutes !== null || invites || joinRequests;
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

// Sends the subscription, what the device wants and the app's language to the server. Returns false when it could not.
async function save({ minutes, invites, joinRequests }) {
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
            body: JSON.stringify({ endpoint, p256dh: keys.p256dh, auth: keys.auth, minutes, invites, joinRequests, language: window.rsipe.language() }),
        });
        if (!response.ok) {
            console.warn(`RSipe could not save the push settings: the API answered ${response.status}.`);
        }
        return response.ok;
    } catch (error) {
        console.warn('RSipe could not save the push settings.', error);
        return false;
    }
}

// All switches change the same subscription and each save sends every setting, so one change waits for the other.
let queue = Promise.resolve();

function inTurn(work) {
    const turn = queue.then(work);
    queue = turn.catch(() => {});
    return turn;
}

// The renewal that is on its way: the Settings page asks for the state of every switch at the same time, and one send
// serves all.
let renewal = null;

function renewed() {
    renewal ??= inTurn(() => save(stored())).finally(() => { renewal = null; });
    return renewal;
}

// Removes the subscription at the server and in the browser, for a device that wants nothing any more. One of the two
// is enough for the pushes to stop: the server deletes a subscription that the push service dropped. Returns false when
// both failed.
async function removeSubscription() {
    let removed = false;
    try {
        removed = (await fetch(subscriptionPath, { method: 'DELETE' })).ok;
    } catch (error) {
        console.warn('RSipe could not remove the push settings at the server.', error);
    }
    try {
        const subscription = await (await registration()).pushManager.getSubscription();
        removed = (await subscription?.unsubscribe()) || removed;
    } catch (error) {
        console.warn('RSipe could not remove the push subscription.', error);
    }
    return removed;
}

// Saves a change that turns something on or sets the reminder's time. Returns 'on', or 'failed' with the old choice kept.
function change(wanted) {
    return inTurn(async () => {
        if (!await save({ ...stored(), ...wanted })) {
            return 'failed';
        }
        store(wanted);
        return 'on';
    });
}

// Called from a tap, and asks for the permission first: a browser asks only while the tap counts.
// Returns 'on', 'off' (the question was closed), 'denied' or 'failed'.
async function ask(wanted) {
    const permission = await Notification.requestPermission();
    if (permission !== 'granted') {
        return permission === 'denied' ? 'denied' : 'off';
    }
    return change(wanted);
}

// Turns one thing off. The subscription stays while something else is on. Returns 'off', or 'failed'.
function switchOff(unwanted) {
    return inTurn(async () => {
        const before = stored();
        const after = { ...before, ...unwanted };
        if (wantsPush(after)) {
            if (!await save(after)) {
                return 'failed';
            }
            store(unwanted);
            return 'off';
        }
        store(unwanted);
        if (!await removeSubscription()) {
            store(Object.fromEntries(Object.keys(unwanted).map(key => [key, before[key]])));
            return 'failed';
        }
        return 'off';
    });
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
    const { minutes } = stored();
    if (minutes === null || Notification.permission !== 'granted') {
        return 'off';
    }
    return await renewed() ? `on:${minutes}` : `failed:${minutes}`;
}

// Same for a kind of notices: 'unsupported', 'denied', 'off', 'on' or 'failed'.
async function noticeState(kind) {
    if (!supported()) {
        return 'unsupported';
    }
    if (Notification.permission === 'denied') {
        return 'denied';
    }
    if (!stored()[kind] || Notification.permission !== 'granted') {
        return 'off';
    }
    return await renewed() ? 'on' : 'failed';
}

export const invitesState = () => noticeState('invites');
export const requestsState = () => noticeState('joinRequests');

export const turnOn = minutes => ask({ minutes });
// A new time for a reminder that is on.
export const setTime = minutes => change({ minutes });
export const turnOff = () => switchOff({ minutes: null });

export const turnInvitesOn = () => ask({ invites: true });
export const turnInvitesOff = () => switchOff({ invites: false });

export const turnRequestsOn = () => ask({ joinRequests: true });
export const turnRequestsOff = () => switchOff({ joinRequests: false });

// After a start, for a signed-in member with something on: sends it again, so a subscription the server or the browser
// lost comes back, and a new session keeps it.
export function refresh() {
    return inTurn(async () => {
        const wanted = stored();
        if (wantsPush(wanted) && supported() && window.rsipe.storage.get(accountKey)?.startsWith('in\n')) {
            await save(wanted);
        }
    });
}
