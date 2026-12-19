// Tests when a new version applies by itself, in src/RSipe.Client/wwwroot/js/update.js: it runs the
// real file in a fake browser with a fake service worker and a fake clock. Needs only Node. From the
// repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const updateScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/update.js', import.meta.url), 'utf8');
const timersText = 'v2\u001e12\u001f1\u001fR\u001f1800000000000\u001f\u001f0\u001fSoup\u001f0';

function fakeWorker(state = 'installed') {
    const worker = { state, messages: [], listeners: {} };
    worker.postMessage = message => worker.messages.push(message.type);
    worker.addEventListener = (type, listener) => { worker.listeners[type] = listener; };
    worker.become = next => {
        worker.state = next;
        worker.listeners.statechange?.();
    };
    return worker;
}

// Runs update.js once. waiting: a worker that waits at load. controller: false for the very first visit.
// afterUpdate: this start follows a reload for an update (the flag in sessionStorage).
function runUpdate({ waiting = null, controller = true, hidden = false, busyPage = false, timers = null, appliedAt = null, afterUpdate = false } = {}) {
    const clock = { now: 1_000_000, timeouts: [], lastId: 0 };
    const listeners = {};
    const documentListeners = {};
    const workerListeners = {};
    const state = { busyPage, reloads: 0, updates: 0, hidden };
    const local = new Map(timers ? [['rsipe.timers', timers]] : []);
    const session = new Map(appliedAt === null ? [] : [['rsipe.update-applied-at', String(clock.now - appliedAt)]]);
    if (afterUpdate) {
        // afterUpdate: true is a flag set a second ago; a number is its age in ms.
        session.set('rsipe.update-reload', String(clock.now - (afterUpdate === true ? 1000 : afterUpdate)));
    }
    const storage = map => ({ getItem: key => map.get(key) ?? null, setItem: (key, value) => map.set(key, value), removeItem: key => map.delete(key) });
    const documentElement = { dataset: {} };
    const registrationListeners = {};
    const registration = {
        waiting,
        installing: null,
        addEventListener: (type, listener) => { registrationListeners[type] = listener; },
        update: () => { state.updates++; return Promise.resolve(); },
    };
    const fetches = [];
    const page = vm.createContext({
        Date: { now: () => clock.now },
        setTimeout: (callback, delay) => {
            clock.timeouts.push({ id: ++clock.lastId, callback, at: clock.now + delay });
            return clock.lastId;
        },
        clearTimeout: id => { clock.timeouts = clock.timeouts.filter(timeout => timeout.id !== id); },
        console: { ...console, warn() {}, error() {} },
        navigator: {
            serviceWorker: {
                controller: controller ? {} : null,
                register: () => Promise.resolve(registration),
                addEventListener: (type, listener) => { workerListeners[type] = listener; },
            },
        },
        document: {
            documentElement,
            get visibilityState() { return state.hidden ? 'hidden' : 'visible'; },
            addEventListener: (type, listener) => { documentListeners[type] = listener; },
            querySelector: () => (state.busyPage ? {} : null),
        },
        addEventListener: (type, listener) => { listeners[type] = listener; },
        removeEventListener: type => { delete listeners[type]; },
        location: { reload: () => { state.reloads++; } },
        localStorage: storage(local),
        sessionStorage: storage(session),
        fetch: (url, init) => new Promise((resolve, reject) => fetches.push({ url, init, resolve, reject })),
    });
    page.window = page;
    page.rsipe = {};
    vm.runInContext(updateScript, page, { filename: 'update.js' });

    // shown: calls of OnUpdateReady (the tap banner). bars: what OnUpdateNotice was told, in order.
    const banner = {
        shown: 0,
        bars: [],
        invokeMethodAsync: (method, kind) => {
            if (method === 'OnUpdateNotice') {
                banner.bars.push(kind);
            } else {
                banner.shown++;
            }
            return Promise.resolve();
        },
    };
    return {
        page, state, banner, registration, documentElement, fetches, local, session, controllerChange: () => workerListeners.controllerchange(),
        flush: () => new Promise(resolve => setImmediate(resolve)),
        // The app has started: the worker is registered and .NET subscribed the banner (UpdateBanner.razor).
        async start() {
            await new Promise(resolve => setImmediate(resolve));
            page.rsipe.update.subscribe(banner);
        },
        tick(ms) {
            clock.now += ms;
            clock.timeouts.filter(timeout => timeout.at <= clock.now).forEach(timeout => timeout.callback());
            clock.timeouts = clock.timeouts.filter(timeout => timeout.at > clock.now);
        },
        input: type => listeners[type]?.({ type }),
        hide(isHidden) {
            state.hidden = isHidden;
            documentListeners.visibilitychange();
        },
        installNew(worker) {
            registration.installing = worker;
            registrationListeners.updatefound();
            worker.become('installed');
        },
        fromWorker: type => workerListeners.message({ data: { type } }),
    };
}

test('a version that arrives after the start applies at once, without the banner (R2)', async () => {
    const app = runUpdate();
    await app.flush();
    const worker = fakeWorker('installing');
    app.installNew(worker);
    assert.deepEqual(worker.messages, [], 'nothing before .NET has started');

    app.page.rsipe.update.subscribe(app.banner);

    assert.deepEqual(worker.messages, [], 'the bar shows first');
    app.tick(1000);
    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
    assert.equal(app.banner.shown, 0);
    assert.ok(app.session.has('rsipe.update-applied-at'));

    app.controllerChange();
    assert.equal(app.state.reloads, 1);
});

test('a version that waits at the start applies at once, without the banner (R1)', async () => {
    const worker = fakeWorker();
    const app = runUpdate({ waiting: worker });
    await app.flush();
    assert.deepEqual(worker.messages, [], 'nothing before .NET has started');

    app.page.rsipe.update.subscribe(app.banner);
    app.tick(1000);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
    assert.equal(app.banner.shown, 0);
});

test('no new version: nothing is sent; the first visit has no controller and applies nothing', async () => {
    const none = runUpdate();
    await none.start();
    assert.equal(none.banner.shown, 0);

    const worker = fakeWorker();
    const first = runUpdate({ waiting: worker, controller: false });
    await first.start();
    assert.deepEqual(worker.messages, []);
});

test('a version that arrives inside the early window applies at once (R2)', async () => {
    const app = runUpdate();
    await app.start();
    const worker = fakeWorker('installing');

    app.tick(9000);
    app.installNew(worker);
    app.tick(1000);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
});

test('after the first input, or after 10 s, a new version shows the banner instead (R2, R6)', async () => {
    for (const end of [
        app => app.input('pointerdown'),
        app => app.input('keydown'),
        app => app.input('wheel'),
        app => app.tick(10000),
    ]) {
        const app = runUpdate();
        await app.start();
        end(app);
        const worker = fakeWorker('installing');

        app.installNew(worker);

        assert.deepEqual(worker.messages, []);
        assert.equal(app.banner.shown, 1);
    }
});

for (const [name, options] of [
    ['a page with memory-only input (editor, cooking mode, sign-in)', { busyPage: true }],
    ['a step timer on the device', { timers: timersText }],
]) {
    test(`never applies by itself with ${name}; the banner shows (R3)`, async () => {
        const app = runUpdate(options);
        await app.start();
        const worker = fakeWorker('installing');

        app.installNew(worker);

        assert.deepEqual(worker.messages, []);
        assert.equal(app.banner.shown, 1);
    });
}

test('never applies while a call that changes data has not answered (R3)', async () => {
    const app = runUpdate();
    await app.start();
    const save = app.page.fetch('/api/v1/recipes', { method: 'POST' });
    app.page.fetch('/api/v1/recipes');
    const worker = fakeWorker('installing');

    app.installNew(worker);
    assert.deepEqual(worker.messages, [], 'a POST is in flight');

    app.fetches[0].resolve({ ok: true });
    await save;
    await app.flush();
    const later = fakeWorker('installing');
    app.installNew(later);
    app.tick(1000);
    assert.deepEqual(later.messages, ['APPLY_IF_ALONE'], 'only a GET is in flight');
});

test('a failed call that changes data stops counting too (R3)', async () => {
    const app = runUpdate();
    await app.start();
    const save = app.page.fetch('/api/v1/recipes', { method: 'PUT' });
    app.fetches[0].reject(new Error('offline'));
    await assert.rejects(save);
    await app.flush();
    const worker = fakeWorker('installing');

    app.installNew(worker);
    app.tick(1000);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
});

test('a timer text with no timer in it does not hold the update back (R3)', async () => {
    const app = runUpdate({ timers: 'v2' });
    await app.start();
    const worker = fakeWorker('installing');

    app.installNew(worker);
    app.tick(1000);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
});

test('something that starts between the apply and the takeover stops the reload; it reloads in the background (R3)', async () => {
    const app = runUpdate();
    await app.start();
    app.installNew(fakeWorker('installing'));

    app.state.busyPage = true;
    app.controllerChange();
    assert.equal(app.state.reloads, 0);
    assert.equal(app.banner.shown, 1, 'the banner is the fallback');

    app.hide(true);
    app.tick(1000);
    assert.equal(app.state.reloads, 0, 'still busy');

    app.state.busyPage = false;
    app.hide(false);
    app.hide(true);
    app.tick(1000);
    assert.equal(app.state.reloads, 1);
});

test('a version that waits after the early window applies when the page goes to the background (R4)', async () => {
    const app = runUpdate();
    await app.start();
    app.input('pointerdown');
    const worker = fakeWorker('installing');
    app.installNew(worker);
    assert.deepEqual(worker.messages, []);
    assert.equal(app.banner.shown, 1);

    app.hide(true);
    app.tick(900);
    assert.deepEqual(worker.messages, [], 'a page that unloads right after going hidden sends nothing');
    app.hide(false);
    app.tick(1000);
    assert.deepEqual(worker.messages, [], 'back in the foreground within the second');

    app.hide(true);
    app.tick(1000);
    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
    app.controllerChange();
    assert.equal(app.state.reloads, 1);
});

test('in the background, a busy page keeps the version waiting; coming back does not apply it (R4)', async () => {
    const app = runUpdate();
    await app.start();
    app.input('pointerdown');
    const worker = fakeWorker('installing');
    app.installNew(worker);

    app.state.busyPage = true;
    app.hide(true);
    app.tick(1000);
    assert.deepEqual(worker.messages, []);

    app.hide(false);
    app.tick(1000);
    assert.deepEqual(worker.messages, []);
    assert.equal(app.state.updates, 1, 'the check for a new version still runs');
});

test('a version that reaches installed while the page is in the background applies at once (R4)', async () => {
    const app = runUpdate({ hidden: true });
    await app.start();
    app.input('pointerdown');
    const worker = fakeWorker('installing');

    app.installNew(worker);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
});

test('at most one automatic apply per minute in a tab (R5)', async () => {
    const blocked = runUpdate({ appliedAt: 30_000 });
    await blocked.start();
    const recent = fakeWorker('installing');
    blocked.installNew(recent);
    assert.deepEqual(recent.messages, []);
    assert.equal(blocked.banner.shown, 1);

    const allowed = runUpdate({ appliedAt: 61_000 });
    await allowed.start();
    const old = fakeWorker('installing');
    allowed.installNew(old);
    allowed.tick(1000);
    assert.deepEqual(old.messages, ['APPLY_IF_ALONE']);
});

test('a worker that does not take over leaves the banner and starts no loop (R5)', async () => {
    const app = runUpdate();
    await app.start();
    const worker = fakeWorker('installing');
    app.installNew(worker);
    app.tick(1000);

    app.tick(4900);
    assert.equal(app.banner.shown, 0, 'the apply is still on its way');
    app.tick(100);
    assert.equal(app.banner.shown, 1, 'no takeover: the banner shows');

    app.hide(true);
    app.tick(1000);
    app.hide(false);
    app.hide(true);
    app.tick(1000);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE'], 'one request only');
    assert.equal(app.state.reloads, 0);

    app.controllerChange();
    assert.equal(app.state.reloads, 1, 'a late takeover still reloads');
});

test('the wait for a takeover adds nothing after a refusal or a tap (R5, R6)', async () => {
    const refused = runUpdate();
    await refused.start();
    refused.installNew(fakeWorker('installing'));
    refused.tick(1000);
    refused.fromWorker('NOT_APPLIED');
    refused.tick(5000);
    assert.equal(refused.banner.shown, 1, 'the refusal showed it once');

    const tapped = runUpdate({ busyPage: false });
    await tapped.start();
    const worker = fakeWorker('installing');
    tapped.installNew(worker);
    tapped.tick(1000);
    tapped.page.rsipe.update.apply();
    tapped.tick(5000);
    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE', 'SKIP_WAITING']);
    assert.equal(tapped.banner.shown, 0, 'a tap in the first seconds leaves the banner out');
});

test('a page that went hidden before .NET started waits for the banner to be ready (R4)', async () => {
    const worker = fakeWorker();
    const app = runUpdate({ waiting: worker, hidden: true });
    await app.flush();
    app.input('pointerdown');
    app.hide(true);
    app.tick(1000);
    assert.deepEqual(worker.messages, [], 'nobody could show the banner yet');

    app.page.rsipe.update.subscribe(app.banner);
    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
});

test('when another window of the app is open the worker refuses and the banner shows (R3)', async () => {
    const app = runUpdate();
    await app.start();
    app.installNew(fakeWorker('installing'));

    app.fromWorker('NOT_APPLIED');

    assert.equal(app.banner.shown, 1);
    app.controllerChange();
    assert.equal(app.state.reloads, 0);
});

test('a tap applies whatever the page is doing (R6)', async () => {
    const worker = fakeWorker();
    const app = runUpdate({ waiting: worker, busyPage: true, timers: timersText });
    await app.start();
    assert.equal(app.banner.shown, 1);

    app.page.rsipe.update.apply();
    assert.deepEqual(worker.messages, ['SKIP_WAITING']);

    app.controllerChange();
    assert.equal(app.state.reloads, 1);
});

test('a tap after the worker took over already reloads at once (R6)', async () => {
    const worker = fakeWorker();
    const app = runUpdate({ waiting: worker, busyPage: true });
    await app.start();
    worker.become('activated');

    app.page.rsipe.update.apply();

    assert.equal(app.state.reloads, 1);
});

test('a takeover that no apply of this window asked for does not reload it', async () => {
    const app = runUpdate({ busyPage: true });
    await app.start();

    app.controllerChange();

    assert.equal(app.state.reloads, 0);
});

test('the fetch wrapper hands the call on as it is', async () => {
    const app = runUpdate();
    await app.start();
    const request = app.page.fetch('/api/v1/health', { method: 'GET' });

    assert.equal(app.fetches[0].url, '/api/v1/health');
    app.fetches[0].resolve('answer');
    assert.equal(await request, 'answer');
});

test('the busy pages of update.js are the pages that block pull-to-refresh in the CSS', () => {
    const css = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/css/step-timers-and-cooking-mode.css', import.meta.url), 'utf8');
    const scriptSelector = /const busyPageSelector = '([^']+)'/.exec(updateScript)?.[1];
    const cssSelector = /html:has\(([^)]+)\)\s*\{\s*overscroll-behavior-y/.exec(css)?.[1];

    assert.ok(scriptSelector, 'busyPageSelector not found in update.js');
    assert.ok(cssSelector, 'the pull-to-refresh rule not found in the CSS');
    assert.equal(scriptSelector, cssSelector);
});

// The update indication (docs/features/app-updates.md, "What the user sees").

test('a visible automatic apply shows the bar for 1 s, then applies', async () => {
    const app = runUpdate();
    await app.start();
    const worker = fakeWorker('installing');

    app.installNew(worker);
    assert.deepEqual(app.banner.bars, ['updating']);
    app.tick(999);
    assert.deepEqual(worker.messages, []);
    app.tick(1);
    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);

    app.controllerChange();
    assert.equal(app.state.reloads, 1);
    assert.equal(app.session.get('rsipe.update-reload'), String(app.page.Date.now()), 'the next start knows it follows an update');
    assert.equal(app.banner.shown, 0);
});

test('something that starts during the bar stops the apply: the bar goes and the tap banner shows', async () => {
    const app = runUpdate();
    await app.start();
    const worker = fakeWorker('installing');
    app.installNew(worker);

    app.state.busyPage = true;
    app.tick(1000);

    assert.deepEqual(worker.messages, []);
    assert.equal(app.banner.shown, 1, 'OnUpdateReady replaces the bar');
    app.controllerChange();
    assert.equal(app.state.reloads, 0);
});

test('a touch during the bar ends the early window: no apply, the tap banner shows', async () => {
    const app = runUpdate();
    await app.start();
    const worker = fakeWorker('installing');
    app.installNew(worker);

    app.input('pointerdown');
    app.tick(1000);

    assert.deepEqual(worker.messages, []);
    assert.equal(app.banner.shown, 1);
    app.controllerChange();
    assert.equal(app.state.reloads, 0);
});

test('an apply that stopped during the bar does not block the background apply for a minute', async () => {
    const app = runUpdate();
    await app.start();
    const worker = fakeWorker('installing');
    app.installNew(worker);
    app.state.busyPage = true;
    app.tick(1000);
    assert.deepEqual(worker.messages, []);
    assert.equal(app.session.has('rsipe.update-applied-at'), false, 'nothing was sent, so nothing is remembered');

    app.state.busyPage = false;
    app.hide(true);
    app.tick(1000);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
});

test('a refusal or a silent worker takes the bar away and shows the tap banner', async () => {
    const refused = runUpdate();
    await refused.start();
    refused.installNew(fakeWorker('installing'));
    refused.tick(1000);
    refused.fromWorker('NOT_APPLIED');
    assert.equal(refused.banner.shown, 1);

    const silent = runUpdate();
    await silent.start();
    silent.installNew(fakeWorker('installing'));
    silent.tick(1000);
    silent.tick(5000);
    assert.equal(silent.banner.shown, 1);
});

test('a version that applies in the background gets no bar and no extra wait', async () => {
    const app = runUpdate({ hidden: true });
    await app.start();
    const worker = fakeWorker('installing');

    app.installNew(worker);

    assert.deepEqual(worker.messages, ['APPLY_IF_ALONE']);
    assert.deepEqual(app.banner.bars, []);
});

test('a tap shows the bar at once and reloads as before; a silent worker gives the button back', async () => {
    const worker = fakeWorker();
    const app = runUpdate({ waiting: worker, busyPage: true });
    await app.start();

    app.page.rsipe.update.apply();
    assert.deepEqual(app.banner.bars, ['updating']);
    assert.deepEqual(worker.messages, ['SKIP_WAITING']);
    app.controllerChange();
    assert.equal(app.state.reloads, 1);
    assert.ok(app.session.get('rsipe.update-reload'));

    const silent = runUpdate({ waiting: fakeWorker(), busyPage: true });
    await silent.start();
    silent.page.rsipe.update.apply();
    silent.tick(5000);
    assert.deepEqual(silent.banner.bars, ['updating', '']);
});

test('every reload for an update leaves the flag: tap on an activated worker, and a reload in the background', async () => {
    const taken = fakeWorker();
    const tap = runUpdate({ waiting: taken, busyPage: true });
    await tap.start();
    taken.become('activated');
    tap.page.rsipe.update.apply();
    assert.equal(tap.state.reloads, 1);
    assert.ok(tap.session.get('rsipe.update-reload'));

    const late = runUpdate();
    await late.start();
    late.installNew(fakeWorker('installing'));
    late.tick(1000);
    late.state.busyPage = true;
    late.controllerChange();
    late.state.busyPage = false;
    late.hide(true);
    late.tick(1000);
    assert.equal(late.state.reloads, 1);
    assert.ok(late.session.get('rsipe.update-reload'));
});

test('the start after an update reads "Updating…" once: the flag is removed, and a plain reload is a normal start', async () => {
    const after = runUpdate({ afterUpdate: true });
    assert.equal('updating' in after.documentElement.dataset, true);
    assert.equal(after.session.has('rsipe.update-reload'), false);

    const plain = runUpdate();
    assert.equal('updating' in plain.documentElement.dataset, false);

    const leftover = runUpdate({ afterUpdate: 61_000 });
    assert.equal('updating' in leftover.documentElement.dataset, false, 'a flag older than a minute is a leftover');
    assert.equal(leftover.session.has('rsipe.update-reload'), false, 'and it is removed');
    await leftover.flush();
    leftover.page.rsipe.update.subscribe(leftover.banner);
    assert.deepEqual(leftover.banner.bars, []);
});

test('a touch after the 10 s of the early window still stops an apply that the bar spans', async () => {
    const app = runUpdate();
    await app.start();
    app.tick(9500);
    const worker = fakeWorker('installing');
    app.installNew(worker);

    app.tick(600);
    app.input('pointerdown');
    app.tick(400);

    assert.deepEqual(worker.messages, []);
    assert.equal(app.banner.shown, 1);
});

test('after an update the "updated" bar shows for 3 s once the first screen is drawn, once per update', async () => {
    const app = runUpdate({ afterUpdate: true });
    await app.flush();
    assert.deepEqual(app.banner.bars, [], 'nothing before .NET subscribed');

    app.page.rsipe.update.subscribe(app.banner);
    assert.deepEqual(app.banner.bars, ['updated']);
    app.tick(2999);
    assert.deepEqual(app.banner.bars, ['updated']);
    app.tick(1);
    assert.deepEqual(app.banner.bars, ['updated', '']);

    app.hide(true);
    app.hide(false);
    assert.deepEqual(app.banner.bars, ['updated', ''], 'once only');
    assert.equal(runUpdate().banner.bars.length, 0);
});

test('an update in the background shows the "updated" bar when the page is visible again', async () => {
    const app = runUpdate({ afterUpdate: true, hidden: true });
    await app.flush();
    app.page.rsipe.update.subscribe(app.banner);
    app.tick(10000);
    assert.deepEqual(app.banner.bars, [], 'nobody looks yet');

    app.hide(false);
    assert.deepEqual(app.banner.bars, ['updated']);
    app.tick(2999);
    assert.deepEqual(app.banner.bars, ['updated']);
    app.tick(1);
    assert.deepEqual(app.banner.bars, ['updated', '']);
});

test('a new version that waits replaces the "updated" bar, and its end does not hide the banner', async () => {
    const app = runUpdate({ afterUpdate: true, busyPage: true });
    await app.flush();
    app.page.rsipe.update.subscribe(app.banner);
    app.installNew(fakeWorker('installing'));
    assert.equal(app.banner.shown, 1);

    app.tick(3000);
    assert.deepEqual(app.banner.bars, ['updated'], 'the timer does not send "" over the banner');
});
