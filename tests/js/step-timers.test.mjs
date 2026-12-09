// Tests src/RSipe.Client/wwwroot/js/step-timers.js, the browser side of the step timers: the chime
// and vibration, and the screen wake lock. It runs the real file with fakes for the browser and a
// clock the test moves. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';

const source = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/step-timers.js', import.meta.url), 'utf8');
// A data: URL, so the file loads as a module whatever Node's own rule for a .js file is.
const { create } = await import(`data:text/javascript;base64,${Buffer.from(source).toString('base64')}`);

// A fake browser. visible: the page's visibility. Time only moves through advance().
function fakeBrowser({ visible = true, vibrate = true, wakeLock = true, audioSession = true, audio = true } = {}) {
    let now = 1_000_000;
    let nextId = 1;
    const timeouts = new Map();
    const listeners = { visibilitychange: [], pointerdown: [], pointerup: [], pointercancel: [], keydown: [] };
    const log = { oscillators: 0, vibrations: [], lockRequests: 0, warnings: [], audioCreated: 0, resumed: 0 };
    const locks = [];

    const document = {
        visibilityState: visible ? 'visible' : 'hidden',
        addEventListener: (type, listener) => listeners[type].push(listener),
    };

    class FakeAudioContext {
        constructor() {
            log.audioCreated++;
            this.state = 'suspended';
            this.currentTime = 0;
            this.destination = {};
        }

        resume() {
            log.resumed++;
            this.state = 'running';
            return Promise.resolve();
        }

        createOscillator() {
            log.oscillators++;
            return { frequency: {}, connect() {}, start() {}, stop() {} };
        }

        createGain() {
            return { gain: { setValueAtTime() {}, exponentialRampToValueAtTime() {} }, connect() {} };
        }
    }

    const navigator = {};
    if (vibrate) {
        navigator.vibrate = pattern => {
            log.vibrations.push(pattern);
            return document.visibilityState === 'visible';
        };
    }
    if (audioSession) {
        navigator.audioSession = { type: 'auto' };
    }
    if (wakeLock) {
        navigator.wakeLock = {
            async request(type) {
                assert.equal(type, 'screen');
                if (document.visibilityState !== 'visible') {
                    throw new Error('NotAllowedError: the page is hidden');
                }
                log.lockRequests++;
                const releaseListeners = [];
                const lock = {
                    released: false,
                    addEventListener: (event, listener) => releaseListeners.push(listener),
                    async release() {
                        lock.released = true;
                    },
                    // What the browser does when the page is hidden.
                    drop() {
                        lock.released = true;
                        releaseListeners.forEach(listener => listener());
                    },
                };
                locks.push(lock);
                return lock;
            },
        };
    }

    const env = {
        document,
        navigator,
        AudioContext: audio ? FakeAudioContext : undefined,
        now: () => now,
        setTimeout(callback, milliseconds) {
            const id = nextId++;
            timeouts.set(id, { at: now + milliseconds, callback });
            return id;
        },
        clearTimeout: id => timeouts.delete(id),
        warn: (...args) => log.warnings.push(args.join(' ')),
    };

    return {
        env,
        log,
        locks,
        navigator,
        document,
        chimes: () => log.oscillators / 2,
        // Moves the clock on, running each timeout that falls due, in order.
        advance(milliseconds) {
            const end = now + milliseconds;
            for (;;) {
                const due = [...timeouts.entries()].filter(([, timeout]) => timeout.at <= end).sort((a, b) => a[1].at - b[1].at)[0];
                if (!due) {
                    break;
                }
                timeouts.delete(due[0]);
                now = Math.max(now, due[1].at);
                due[1].callback();
            }
            now = end;
        },
        now: () => now,
        pending: () => timeouts.size,
        show(visibleNow) {
            document.visibilityState = visibleNow ? 'visible' : 'hidden';
            listeners.visibilitychange.forEach(listener => listener());
        },
        // A tap: what the page sees of one.
        touch() {
            this.touchDown();
            this.touchUp();
        },
        touchDown() {
            listeners.pointerdown.forEach(listener => listener({ type: 'pointerdown', pointerType: 'touch' }));
        },
        touchUp() {
            listeners.pointerup.forEach(listener => listener({ type: 'pointerup', pointerType: 'touch' }));
        },
        touchCancel() {
            listeners.pointercancel.forEach(listener => listener({ type: 'pointercancel', pointerType: 'touch' }));
        },
        mouseDown() {
            listeners.pointerdown.forEach(listener => listener({ type: 'pointerdown', pointerType: 'mouse' }));
        },
        pressKey() {
            listeners.keydown.forEach(listener => listener({ type: 'keydown' }));
        },
    };
}

const settle = () => new Promise(resolve => setImmediate(resolve));

test('ring: chimes at once, then every 4 s, and goes quiet 1 minute after the end', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.arm();

    timers.ring('7:3', browser.now());
    assert.equal(browser.chimes(), 1);

    browser.advance(3999);
    assert.equal(browser.chimes(), 1);
    browser.advance(1);
    assert.equal(browser.chimes(), 2);

    // 1 minute after the end: chimes at 0, 4, 8, ..., 56 s are 15; none at 60 s or later.
    browser.advance(120000);
    assert.equal(browser.chimes(), 15);
    assert.equal(browser.pending(), 0, 'the loop stops by itself');
    assert.equal(timers.status().ringing, 0);
});

test('ring: stops at Stop, and starts no chime after it', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.ring('7:3', browser.now());
    browser.advance(8000);
    assert.equal(browser.chimes(), 3);

    timers.silence('7:3');
    browser.advance(60000);

    assert.equal(browser.chimes(), 3);
    assert.equal(browser.pending(), 0);
    assert.deepEqual(browser.log.vibrations.at(-1), 0, 'a running vibration is cancelled');
});

test('ring: timers that end together share one chime', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    timers.ring('7:3', browser.now());
    timers.ring('7:4', browser.now());
    timers.ring('2:1', browser.now());

    assert.equal(browser.chimes(), 1);
    assert.equal(timers.status().ringing, 3);
    browser.advance(4000);
    assert.equal(browser.chimes(), 2, 'one chime for all three, not three');
});

test('ring: Stop of one timer keeps the others ringing', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.ring('7:3', browser.now());
    timers.ring('7:4', browser.now());

    timers.silence('7:3');
    browser.advance(4000);
    assert.equal(browser.chimes(), 2);

    timers.silence('7:4');
    browser.advance(60000);
    assert.equal(browser.chimes(), 2);
});

test('ring: a timer that ended more than a minute ago chimes once', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    timers.ring('7:3', browser.now() - 5 * 60000);

    assert.equal(browser.chimes(), 1);
    assert.equal(timers.status().ringing, 0);
    browser.advance(60000);
    assert.equal(browser.chimes(), 1);
});

test('ring: a timer that ended 20 s ago rings for the 40 s that are left', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    timers.ring('7:3', browser.now() - 20000);
    browser.advance(120000);

    // At 0, 4, ..., 36 s from now: 10 chimes.
    assert.equal(browser.chimes(), 10);
});

test('ring: a second timer that ends later while one rings chimes at once', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.ring('7:3', browser.now());
    browser.advance(2000);

    timers.ring('7:4', browser.now());

    assert.equal(browser.chimes(), 2);
});

test('ring: vibrates with each chime while the app is visible, and not while it is hidden', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.ring('7:3', browser.now());
    browser.advance(4000);
    assert.equal(browser.log.vibrations.length, 2);
    assert.deepEqual(browser.log.vibrations[0], [200, 100, 200]);

    browser.show(false);
    browser.advance(4000);

    assert.equal(browser.log.vibrations.length, 2, 'a hidden page is refused by the browser, so no call');
    assert.equal(browser.chimes(), 3, 'the sound goes on');
});

test('ring: a browser without vibration or audio still works', () => {
    const browser = fakeBrowser({ vibrate: false, audio: false });
    const timers = create(browser.env);

    timers.ring('7:3', browser.now());
    browser.advance(8000);

    assert.equal(timers.status().chimes, 3);
    assert.equal(browser.log.warnings.length, 0);
    assert.equal(browser.log.vibrations.length, 0);
});

test('arm: wakes the audio and asks for playback, so the silent switch does not mute it', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    timers.arm();

    assert.equal(browser.navigator.audioSession.type, 'playback');
    assert.equal(timers.status().audioState, 'running');
    assert.equal(browser.log.audioCreated, 1);
    timers.arm();
    assert.equal(browser.log.audioCreated, 1, 'one audio context for the whole run');
});

test('arm: a browser without audioSession or AudioContext is fine', () => {
    const browser = fakeBrowser({ audioSession: false, audio: false });
    const timers = create(browser.env);

    timers.arm();

    assert.equal(timers.status().audioState, null);
    assert.equal(browser.log.warnings.length, 0);
});

test('ring: a timer restored after a restart wakes the audio itself', () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    timers.ring('7:3', browser.now() - 5 * 60000);

    assert.equal(browser.log.audioCreated, 1);
    assert.equal(timers.status().audioState, 'running');
});

test('scrollTo: scrolls the element with that id to the middle, and ignores an id that is not there', () => {
    const browser = fakeBrowser();
    const scrolled = [];
    browser.document.getElementById = id => (id === 'step-4' ? { scrollIntoView: options => scrolled.push(options) } : null);
    const timers = create(browser.env);

    timers.scrollTo('step-4');
    timers.scrollTo('step-9');

    assert.deepEqual(scrolled, [{ block: 'center' }]);
});

test('holdScreen: takes the lock, keeps one, and lets it go', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    await timers.holdScreen(true);
    await timers.holdScreen(true);
    assert.equal(browser.log.lockRequests, 1, 'one lock, not one per call');
    assert.equal(timers.status().screenHeld, true);

    await timers.holdScreen(false);
    assert.equal(browser.locks[0].released, true);
    assert.equal(timers.status().screenHeld, false);
});

test('holdScreen: the lock is taken again when the app becomes visible after being hidden', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    let visibleCalls = 0;
    timers.init(() => visibleCalls++);
    await timers.holdScreen(true);

    // The browser drops the lock when the page goes to the background.
    browser.show(false);
    browser.locks[0].drop();
    assert.equal(timers.status().screenHeld, false);
    assert.equal(browser.log.lockRequests, 1, 'no request from a hidden page');

    browser.show(true);
    await settle();

    assert.equal(browser.log.lockRequests, 2);
    assert.equal(timers.status().screenHeld, true);
    assert.equal(visibleCalls, 1, '.NET is told the app is visible again');
});

test('holdScreen: no lock is taken while the page is hidden, one is taken once it shows', async () => {
    const browser = fakeBrowser({ visible: false });
    const timers = create(browser.env);
    timers.init(() => {});

    await timers.holdScreen(true);
    assert.equal(browser.log.lockRequests, 0);

    browser.show(true);
    await settle();
    assert.equal(browser.log.lockRequests, 1);
});

test('holdScreen: nothing is taken again after it was let go', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.holdScreen(true);
    await timers.holdScreen(false);

    browser.show(false);
    browser.show(true);
    await settle();

    assert.equal(browser.log.lockRequests, 1);
});

test('holdScreen: a lock that arrives after it was let go is released at once', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    const taking = timers.holdScreen(true);
    await timers.holdScreen(false);
    await taking;

    assert.equal(browser.locks[0].released, true);
    assert.equal(timers.status().screenHeld, false);
});

test('holdScreen: a refused lock is a warning, not a failure', async () => {
    const browser = fakeBrowser();
    browser.navigator.wakeLock.request = async () => {
        throw new Error('NotAllowedError: low battery');
    };
    const timers = create(browser.env);

    await timers.holdScreen(true);

    assert.equal(timers.status().screenHeld, false);
    assert.equal(browser.log.warnings.length, 1);
    // A later try is allowed: the refusal does not stick.
    browser.navigator.wakeLock.request = async () => ({ addEventListener() {}, release: async () => {} });
    await timers.holdScreen(true);
    assert.equal(timers.status().screenHeld, true);
});

test('holdScreen: a browser without wake lock does nothing', async () => {
    const browser = fakeBrowser({ wakeLock: false });
    const timers = create(browser.env);

    await timers.holdScreen(true);

    assert.equal(timers.status().screenHeld, false);
    assert.equal(browser.log.warnings.length, 0);
});

const thirtyMinutes = 30 * 60000;

test('cooking: holds the lock while cooking mode is open and lets it go when it closes', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});

    await timers.cooking(true);
    assert.equal(timers.status().screenHeld, true);
    assert.equal(timers.status().screenWanted, true);
    assert.equal(browser.log.lockRequests, 1);

    await timers.cooking(false);
    assert.equal(browser.locks[0].released, true);
    assert.equal(timers.status().screenHeld, false);
    assert.equal(timers.status().screenWanted, false);
    assert.equal(browser.pending(), 0, 'no idle timer is left behind');
});

test('cooking: a second open call keeps the one lock', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    await timers.cooking(true);
    await timers.cooking(true);

    assert.equal(browser.log.lockRequests, 1);
});

test('cooking: a running timer that ends within the hour keeps the lock after cooking mode closes', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    await timers.cooking(true);
    await timers.holdScreen(true);
    await timers.cooking(false);

    assert.equal(timers.status().screenHeld, true, 'the timers still want it');
    assert.equal(browser.locks[0].released, false);
    assert.equal(browser.log.lockRequests, 1, 'the same lock, not a new one');

    await timers.holdScreen(false);
    assert.equal(timers.status().screenHeld, false, 'neither reason is left');
});

test('cooking: no timer left keeps the lock while cooking mode is open', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);

    await timers.holdScreen(true);
    await timers.cooking(true);
    await timers.holdScreen(false);

    assert.equal(timers.status().screenHeld, true, 'cooking mode still wants it');
    assert.equal(browser.locks[0].released, false);
});

test('cooking: lets the lock go after 30 minutes without a touch, and takes it again at the next touch', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);

    browser.advance(thirtyMinutes - 1000);
    await settle();
    assert.equal(timers.status().screenHeld, true, 'still held just before 30 minutes');

    browser.advance(1000);
    await settle();
    assert.equal(timers.status().screenHeld, false);
    assert.equal(timers.status().screenWanted, false);
    assert.equal(timers.status().cookingIdle, true);
    assert.equal(browser.locks[0].released, true);

    browser.touch();
    await settle();
    assert.equal(timers.status().screenHeld, true);
    assert.equal(timers.status().cookingIdle, false);
    assert.equal(browser.log.lockRequests, 2);
});

test('cooking: a touch or key press moves the 30 minutes on', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);

    browser.advance(20 * 60000);
    browser.touch();
    browser.advance(20 * 60000);
    await settle();
    assert.equal(timers.status().screenHeld, true, '40 minutes in, 20 after the touch');

    browser.pressKey();
    browser.advance(29 * 60000);
    await settle();
    assert.equal(timers.status().screenHeld, true, '29 minutes after the key press');

    browser.advance(2 * 60000);
    await settle();
    assert.equal(timers.status().screenHeld, false, '31 minutes after the key press');
});

test('cooking: an idle cooking mode keeps the lock while a timer wants it', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);
    await timers.holdScreen(true);

    browser.advance(thirtyMinutes);
    await settle();

    assert.equal(timers.status().cookingIdle, true);
    assert.equal(timers.status().screenHeld, true);
    assert.equal(browser.locks[0].released, false);
});

test('cooking: a touch outside cooking mode takes no lock', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});

    browser.touch();
    await settle();

    assert.equal(browser.log.lockRequests, 0);
});

test('cooking: a touch asks again after a refused lock', async () => {
    const browser = fakeBrowser();
    const request = browser.navigator.wakeLock.request;
    browser.navigator.wakeLock.request = async () => {
        throw new Error('NotAllowedError: no tap');
    };
    const timers = create(browser.env);
    timers.init(() => {});

    await timers.cooking(true);
    assert.equal(timers.status().screenHeld, false);

    browser.navigator.wakeLock.request = request;
    browser.touch();
    await settle();
    assert.equal(timers.status().screenHeld, true);
});

test('cooking: a touch asks for the lock at pointerup (the tap), not at pointerdown; a mouse press asks at once', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);
    browser.advance(thirtyMinutes + 1000);
    await settle();
    assert.equal(timers.status().screenHeld, false);
    const requests = browser.log.lockRequests;

    browser.touchDown();
    await settle();
    assert.equal(browser.log.lockRequests, requests, 'no request at the touch start');
    browser.touchUp();
    await settle();
    assert.equal(browser.log.lockRequests, requests + 1, 'one request at the tap');
    assert.equal(timers.status().screenHeld, true);

    browser.advance(thirtyMinutes + 1000);
    await settle();
    assert.equal(timers.status().screenHeld, false);
    browser.mouseDown();
    await settle();
    assert.equal(timers.status().screenHeld, true, 'a mouse press is a tap at pointerdown');
});

test('cooking: a touch that becomes a scroll (pointercancel) takes the lock again, and its start moves the idle time on', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);
    browser.advance(thirtyMinutes - 1000);
    browser.touchDown();
    browser.advance(thirtyMinutes - 1000);
    await settle();
    assert.equal(timers.status().screenHeld, true, 'the touch start moved the 30 minutes on');

    browser.advance(2000);
    await settle();
    assert.equal(timers.status().screenHeld, false);
    browser.touchDown();
    browser.touchCancel();
    await settle();
    assert.equal(timers.status().screenHeld, true);
});

test('cooking: the app hidden for longer than the idle time comes back idle', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);

    browser.show(false);
    browser.locks[0].drop();
    browser.advance(thirtyMinutes + 60000);
    browser.show(true);
    await settle();

    assert.equal(timers.status().cookingIdle, true);
    assert.equal(timers.status().screenHeld, false);
    browser.touch();
    await settle();
    assert.equal(timers.status().screenHeld, true);
});

test('cooking: the lock is taken again when the app becomes visible', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);

    browser.show(false);
    browser.locks[0].drop();
    assert.equal(timers.status().screenHeld, false);
    browser.show(true);
    await settle();

    assert.equal(timers.status().screenHeld, true);
    assert.equal(browser.log.lockRequests, 2);
});

test('cooking: closing it and opening it again starts the 30 minutes again', async () => {
    const browser = fakeBrowser();
    const timers = create(browser.env);
    timers.init(() => {});
    await timers.cooking(true);
    browser.advance(25 * 60000);
    await timers.cooking(false);
    await timers.cooking(true);

    browser.advance(25 * 60000);
    await settle();

    assert.equal(timers.status().screenHeld, true, '25 minutes after the second open');
});
