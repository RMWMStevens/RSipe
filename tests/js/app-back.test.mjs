// Tests Back in src/RSipe.Client/wwwroot/js/app.js (docs/features/back-and-quitting.md): the start screen is the bottom
// of the history, once, and in the installed app a "guard" entry on it lets the app ask before Back closes it. It runs
// the real file in a fake browser whose moves fire popstate, as a browser's do.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

const home = 'http://rsipe.test/app/';
const firefox = version => `Mozilla/5.0 (Android 14; Mobile; rv:${version}.0) Gecko/${version}.0 Firefox/${version}.0`;
const chrome = 'Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0 Mobile Safari/537.36';

// One window: its entries, a move that fires popstate a turn later, and Blazor as a popstate listener that comes
// after app.js, which counts what it hears. With skipsUntapped, Back skips an entry that got no tap while it was
// shown, as Firefox for Android does (docs/features/back-and-quitting.md); a script's move (go) skips nothing.
// With seed, the window starts on the last of the given entries, as a reload after an update leaves them.
function open({ startUrl = home, installed = true, userAgent = chrome, stored = {}, skipsUntapped = false, seed = null } = {}) {
    let entries = (seed ?? [{ state: null, url: startUrl }]).map(entry => ({ tapped: false, ...entry }));
    let index = entries.length - 1;
    let closed = false;
    const listeners = {};
    const heard = [];
    const timers = [];
    const resolve = url => (url === undefined ? entries[index].url : new URL(url, entries[index].url).href);
    const fire = (type, event) => {
        let stopped = false;
        event.stopImmediatePropagation = () => { stopped = true; };
        for (const listener of listeners[type] ?? []) {
            listener(event);
            if (stopped) {
                return;
            }
        }
    };
    const go = delta => queueMicrotask(() => {
        if (index + delta < 0) {
            closed = true;
            return;
        }
        index += delta;
        fire('popstate', {});
    });
    const back = () => {
        if (!skipsUntapped) {
            go(-1);
            return;
        }
        queueMicrotask(() => {
            let target = index - 1;
            while (target >= 0 && !entries[target].tapped) {
                target--;
            }
            if (target < 0) {
                closed = true;
                return;
            }
            index = target;
            fire('popstate', {});
        });
    };
    // Each entry keeps its own scroll mode, and a push copies the current one, as a browser does.
    const history = {
        get state() { return entries[index].state; },
        get scrollRestoration() { return entries[index].mode ?? 'auto'; },
        set scrollRestoration(mode) { entries[index].mode = mode; },
        pushState(state, unused, url) {
            entries = [...entries.slice(0, index + 1), { state, url: resolve(url), mode: entries[index].mode, tapped: false }];
            index++;
        },
        replaceState(state, unused, url) {
            entries[index] = { state, url: resolve(url), mode: entries[index].mode, tapped: entries[index].tapped };
        },
        back,
        go,
    };
    const location = {
        get href() { return entries[index].url; },
        get pathname() { return new URL(entries[index].url).pathname; },
    };
    const { page, values } = runApp({
        stored,
        navigator: { language: 'en', userAgent },
        globals: {
            history,
            location,
            Element: class {},
            matchMedia: query => ({ matches: installed && query.includes('standalone'), addEventListener: () => {} }),
            addEventListener: (type, listener) => (listeners[type] ??= []).push(listener),
            removeEventListener: () => {},
            setTimeout: (callback, milliseconds) => (milliseconds ? 0 : timers.push(callback)),
            clearTimeout: () => {},
        },
    });
    // Blazor listens after app.js, and reads the entry's state as it hears the move.
    page.addEventListener('popstate', () => heard.push({ url: location.href, userState: history.state?.userState ?? null }));
    const settle = async () => {
        for (let turn = 0; turn < 10; turn++) {
            await null;
            timers.splice(0).forEach(callback => callback());
        }
    };
    let count = 0;
    // A tap marks the entry that is current when it starts, before the click's own listeners run.
    const tap = (isTrusted = true) => {
        if (isTrusted) {
            entries[index].tapped = true;
        }
        fire('click', { target: { closest: () => null, matches: () => false }, isTrusted });
    };
    return {
        page,
        values,
        settle,
        tap,
        heard,
        get closed() { return closed; },
        get mode() { return history.scrollRestoration; },
        get url() { return entries[index].url.replace(home, '/'); },
        // The entries up to the current one, the guard marked.
        stack: () => entries.slice(0, index + 1).map(entry => entry.url.replace(home, '/') + (entry.state?.rsipeQuit ? ` (${entry.state.rsipeQuit})` : '')),
        // A tap on a link, and the push Blazor makes for it.
        open(path) {
            tap();
            page.history.pushState({ _index: ++count, userState: null }, '', `/app/${path}`);
        },
        // A tap on a tab or a button of the top bar, as NavigationHistory.GoToPlaceAsync runs it.
        async place(path) {
            tap();
            const move = page.rsipe.history.leaveForPlace();
            await settle();
            if (await move) {
                page.history.pushState({ _index: ++count, userState: null }, '', `/app/${path}`);
            }
        },
        // A tap on "RSipe" or the Recipes tab.
        async toHome() {
            tap();
            const moved = page.rsipe.history.toHome();
            await settle();
            return moved;
        },
        async back() {
            history.back();
            await settle();
        },
    };
}

test('a main place is opened on the start screen alone, whatever was open', async () => {
    const app = open({ installed: false });
    await app.place('week');
    app.open('week/at-home');
    assert.deepEqual(app.stack(), ['/', '/week', '/week/at-home']);
    await app.place('shopping');
    assert.deepEqual(app.stack(), ['/', '/shopping']);
    await app.toHome();
    assert.deepEqual(app.stack(), ['/']);
});

test("Roel's route ends as You and then the start screen", async () => {
    const app = open({ installed: false });
    await app.place('week');
    app.open('week/at-home');
    await app.place('shopping');
    await app.toHome();
    await app.place('account');
    app.open('settings');
    await app.back();
    app.open('people');
    await app.back();
    assert.equal(app.url, '/account');
    await app.back();
    assert.equal(app.url, '/');
    await app.back();
    assert.equal(app.closed, true);
});

test('the move before a main place is not heard by Blazor, so no page flashes by', async () => {
    const app = open({ installed: false });
    await app.place('week');
    app.open('week/at-home');
    app.heard.length = 0;
    await app.place('shopping');
    assert.deepEqual(app.heard, []);
});

test('a second tap on a tab while the first is on its way does nothing', async () => {
    const app = open({ installed: false });
    await app.place('week');
    app.open('week/at-home');
    const first = app.page.rsipe.history.leaveForPlace();
    // Both before the move lands.
    const second = app.page.rsipe.history.leaveForPlace();
    assert.equal(app.page.rsipe.history.toHome(), true);
    assert.equal(await second, false);
    await first;
    assert.equal(app.url, '/');
});

test('on the start screen there is nothing to go back over', async () => {
    const app = open({ installed: false });
    assert.equal(await app.toHome(), false);
});

test('a start on another page gets the start screen under it at the first tap', async () => {
    const app = open({ startUrl: `${home}recipes/1`, installed: false });
    app.tap();
    assert.deepEqual(app.stack(), ['/', '/recipes/1']);
    app.tap();
    assert.deepEqual(app.stack(), ['/', '/recipes/1']);
    await app.back();
    assert.equal(app.url, '/');
});

test('a start in the editor gets the start screen as the entry before the editor', () => {
    const app = open({ startUrl: `${home}recipes/1/edit`, installed: false });
    app.tap();
    assert.equal(app.page.rsipe.history.editorBefore(), home);
    assert.equal(app.page.rsipe.history.editorDepth(), 1);
});

test('in the installed app, the first Back on the start screen is heard with the question, the next closes', async () => {
    const app = open();
    app.tap();
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)']);
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    assert.equal(app.closed, false);
    await app.back();
    assert.equal(app.closed, true);
});

test('a tap after the question lays the guard again', async () => {
    const app = open();
    app.tap();
    await app.back();
    app.tap();
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)']);
});

test('Back from a page lands on the start screen, and the next one asks', async () => {
    const app = open();
    await app.place('week');
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
});

test('a start on another page in the installed app asks too', async () => {
    const app = open({ startUrl: `${home}week` });
    app.tap();
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)', '/week']);
});

test('a main place opened from the guard keeps it under the page', async () => {
    const app = open();
    await app.place('week');
    app.open('week/at-home');
    await app.place('account');
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)', '/account']);
});

test('a replace of the start screen keeps what Back needs there', async () => {
    const app = open();
    app.tap();
    app.page.history.replaceState({ _index: 0, userState: null }, '', '/app/');
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)']);
    await app.back();
    app.page.history.replaceState({ _index: 0, userState: null }, '', '/app/');
    assert.equal(app.page.history.state.userState, 'quit-ask');
});

for (const version of [162, 163]) {
    test(`in Firefox ${version} every Back on the start screen stays there`, async () => {
        const app = open({ userAgent: firefox(version), stored: { 'rsipe.quit': 'off' } });
        app.tap();
        for (let back = 0; back < 3; back++) {
            await app.back();
            assert.equal(app.heard.at(-1).userState, 'quit-swipe');
        }
        assert.equal(app.closed, false);
        assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)']);
    });
}

test('Firefox 164 asks as other browsers do', async () => {
    const app = open({ userAgent: firefox(164) });
    app.tap();
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    await app.back();
    assert.equal(app.closed, true);
});

test('with the question off, no guard is laid', async () => {
    const app = open({ stored: { 'rsipe.quit': 'off' } });
    app.tap();
    assert.deepEqual(app.stack(), ['/']);
    await app.back();
    assert.equal(app.closed, true);
});

test('turned off after the guard was laid, the next Back that reaches it closes the app with one more', async () => {
    const app = open();
    app.tap();
    await app.place('settings');
    app.values.set('rsipe.quit', 'off');
    await app.back();
    assert.equal(app.url, '/');
    assert.deepEqual(app.stack(), ['/']);
    assert.equal(app.page.history.state.rsipeGuardAbove, undefined);
    await app.back();
    assert.equal(app.closed, true);
});

test('turned off, the start screen no longer asks on a later visit', async () => {
    const app = open();
    app.tap();
    await app.place('settings');
    app.values.set('rsipe.quit', 'off');
    await app.back();
    await app.place('week');
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
    await app.back();
    assert.equal(app.closed, true);
});

test('turned off, a move the caller goes on from reaches a start screen that does not ask', async () => {
    const app = open();
    app.tap();
    await app.place('settings');
    app.values.set('rsipe.quit', 'off');
    await app.back();
    await app.place('recipes/new');
    const moved = app.page.rsipe.history.goAndWait(-1);
    await app.settle();
    assert.equal(await moved, true);
    assert.equal(app.heard.at(-1).userState, null);
});

test('turned off, the start screen and a page pushed from it let the browser restore scroll again', async () => {
    const app = open();
    app.tap();
    await app.place('settings');
    app.values.set('rsipe.quit', 'off');
    await app.back();
    assert.equal(app.mode, 'auto');
    app.open('week');
    assert.equal(app.mode, 'auto');
});

test('the installed app on a PC has no guard', () => {
    const app = open({ userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/159.0 Safari/537.36' });
    app.tap();
    assert.deepEqual(app.stack(), ['/']);
});

test('a move the caller goes on from lays no second guard and moves no further', async () => {
    const app = open();
    app.tap();
    app.open('recipes/new');
    app.values.set('rsipe.quit', 'off');
    const moved = app.page.rsipe.history.goAndWait(-1);
    await app.settle();
    assert.equal(await moved, true);
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)']);
});

test('a browser tab has no guard', () => {
    const app = open({ installed: false });
    app.tap();
    assert.deepEqual(app.stack(), ['/']);
});

test('a click a script makes lays nothing', () => {
    const app = open({ startUrl: `${home}week`, installed: false });
    app.tap(false);
    assert.deepEqual(app.stack(), ['/week']);
});

// The Firefox skip and the step forward to the guard: docs/features/back-and-quitting.md.
test('in Firefox, Back from a page opened by the first tap gives the start screen without a message', async () => {
    const app = open({ userAgent: firefox(162), skipsUntapped: true });
    app.open('about');
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)', '/about']);
    const heard = app.heard.length;
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.length - heard, 1);
    assert.equal(app.heard.at(-1).userState, null);
    // The guard's scroll mode is 'auto', so the browser gives the start screen back at its scroll place.
    assert.equal(app.mode, 'auto');
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-swipe');
});

test('in Firefox, a start on another page gets the start screen on Back without a message', async () => {
    const app = open({ startUrl: `${home}about`, userAgent: firefox(162), skipsUntapped: true });
    app.tap();
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)', '/about']);
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-swipe');
});

test('in Firefox 164, Back from a page gives the start screen, then asks and closes', async () => {
    const app = open({ userAgent: firefox(164), skipsUntapped: true });
    app.open('about');
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    await app.back();
    assert.equal(app.closed, true);
});

test('in Firefox, a tap on the start screen before the link keeps Back on the guard', async () => {
    const app = open({ userAgent: firefox(162), skipsUntapped: true });
    app.tap();
    app.open('about');
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
    assert.equal(app.mode, 'auto');
});

test('a page a script opens from the base without a tap keeps the guard under it', async () => {
    const app = open({ userAgent: firefox(164), skipsUntapped: true });
    app.tap();
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    app.page.history.pushState({ _index: 1, userState: null }, '', '/app/about');
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)', '/about']);
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
});

test('in Chrome, a page a script opens from the base without a tap keeps the guard under it', async () => {
    const app = open();
    app.tap();
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    app.page.history.pushState({ _index: 1, userState: null }, '', '/app/about');
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)', '/about']);
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
    assert.deepEqual(app.stack(), ['/ (base)', '/ (guard)']);
});

// A base and a page as the previous version laid them: on main a script's push from the base laid no guard, and
// the state survives the reload an update makes. Back from that page keeps main's behaviour: the message, then
// the next Back closes. Stepping forward instead would land on the page again, Back after Back.
test('a base and page laid by the previous version keep its behaviour: the message, then close', async () => {
    const app = open({
        seed: [
            { state: { _index: 0, rsipeDepth: 0, rsipeQuit: 'base', userState: 'quit-ask' }, url: home, tapped: true },
            { state: { _index: 1, userState: null, rsipePrevious: home, rsipeDepth: 1 }, url: `${home}about` },
        ],
    });
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    assert.equal(app.closed, false);
    await app.back();
    assert.equal(app.closed, true);
});

test('in Firefox, a replace on the base keeps the step forward working', async () => {
    const app = open({ userAgent: firefox(164), skipsUntapped: true });
    app.tap();
    // A script pushes a page from the guard, without a tap, so Back skips the guard and lands on the base.
    app.page.history.pushState({ _index: 1, userState: null }, '', '/app/about');
    await app.back();
    assert.equal(app.heard.at(-1).userState, null);
    await app.back();
    assert.equal(app.heard.at(-1).userState, 'quit-ask');
    // Blazor replaces the base's state while the message shows; the replace keeps what the step forward needs.
    app.page.history.replaceState({ _index: 0, userState: null }, '', '/app/');
    app.page.history.go(2);
    await app.settle();
    await app.back();
    assert.equal(app.url, '/');
    assert.equal(app.heard.at(-1).userState, null);
});
