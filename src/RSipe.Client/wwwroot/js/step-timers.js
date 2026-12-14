// The browser side of the step timers: the chime and vibration at the end of a timer, and the screen
// wake lock while a timer runs or cooking mode is open. .NET counts the time
// (Services/StepTimerService.cs); this file only reaches what .NET can't. An ES module that .NET
// imports on first use with JSHost.ImportAsync (Services/StepTimerScript.cs): when a timer exists, when a
// recipe page shows a step, or when cooking mode opens.
// tests/js/step-timers.test.mjs tests it, with fakes for the browser.

// A chime sounds every 4 s until Stop is tapped, and goes quiet 1 minute after the timer ended.
const chimeEveryMs = 4000;
const ringForMs = 60000;
// Timers that end together share one chime: a chime within this time of the last one is skipped.
const sameChimeMs = 500;
// Cooking mode lets the screen lock go after this long without a touch or key press.
const cookingIdleMs = 30 * 60000;

/**
 * Makes the timer functions on top of an environment, so a test can pass a fake browser.
 * @param {{ document: any, navigator: any, AudioContext: any, setTimeout: Function, clearTimeout: Function, now: () => number, warn: Function }} env
 */
export function create(env) {
    let audio = null;
    // Screen lock: held by the browser (a WakeLockSentinel), or being requested. Two reasons want it,
    // and either one is enough: a timer that ends within the hour (timersWantScreen), and cooking mode
    // being open and not idle (cookingOpen, cookingIdle).
    let timersWantScreen = false;
    let cookingOpen = false;
    let cookingIdle = false;
    let lastTouchAt = 0;
    let idleTimer = null;
    let sentinel = null;
    let requesting = false;
    const screenWanted = () => timersWantScreen || (cookingOpen && !cookingIdle);
    // Timers that ring: key -> the time (ms) they stop ringing at.
    const ringing = new Map();
    let chimeTimer = null;
    let lastChimeAt = -Infinity;
    const counts = { chimes: 0, vibrations: 0, vibrationsAccepted: 0 };

    function ensureAudio() {
        if (!audio) {
            const Context = env.AudioContext;
            if (!Context) {
                return null;
            }
            try {
                audio = new Context();
            } catch (error) {
                env.warn('RSipe has no sound for timers: no audio context.', error);
                return null;
            }
        }
        if (audio.state === 'suspended') {
            Promise.resolve(audio.resume()).catch(error => env.warn('RSipe could not wake the audio.', error));
        }
        return audio;
    }

    // One tone: a short sine with a soft start and end, so it does not click.
    function tone(context, frequency, delay, length) {
        const start = context.currentTime + delay;
        const oscillator = context.createOscillator();
        const gain = context.createGain();
        oscillator.type = 'sine';
        oscillator.frequency.value = frequency;
        gain.gain.setValueAtTime(0.0001, start);
        gain.gain.exponentialRampToValueAtTime(0.4, start + 0.02);
        gain.gain.exponentialRampToValueAtTime(0.0001, start + length);
        oscillator.connect(gain);
        gain.connect(context.destination);
        oscillator.start(start);
        oscillator.stop(start + length + 0.05);
    }

    // Two notes, high then higher, and a short buzz where the device vibrates (Chrome on Android, while
    // the app is visible: the browser refuses it for a hidden page).
    function chime() {
        lastChimeAt = env.now();
        counts.chimes++;
        const context = ensureAudio();
        if (context) {
            try {
                tone(context, 880, 0, 0.35);
                tone(context, 1175, 0.4, 0.5);
            } catch (error) {
                env.warn('RSipe could not play the timer sound.', error);
            }
        }
        vibrate([200, 100, 200]);
    }

    function vibrate(pattern) {
        if (typeof env.navigator.vibrate !== 'function' || env.document.visibilityState !== 'visible') {
            return;
        }
        try {
            counts.vibrations++;
            if (env.navigator.vibrate(pattern)) {
                counts.vibrationsAccepted++;
            }
        } catch (error) {
            env.warn('RSipe could not vibrate.', error);
        }
    }

    function nextChime() {
        chimeTimer = null;
        const now = env.now();
        for (const [key, until] of ringing) {
            if (until <= now) {
                ringing.delete(key);
            }
        }
        if (ringing.size === 0) {
            return;
        }
        chime();
        chimeTimer = env.setTimeout(nextChime, chimeEveryMs);
    }

    async function syncScreenLock() {
        if (!env.navigator.wakeLock) {
            return;
        }
        if (!screenWanted()) {
            const held = sentinel;
            sentinel = null;
            if (held) {
                held.release().catch(error => env.warn('RSipe could not let the screen lock go.', error));
            }
            return;
        }
        // The browser drops the lock when the page is hidden, and refuses a request from a hidden page.
        if (sentinel || requesting || env.document.visibilityState !== 'visible') {
            return;
        }
        requesting = true;
        try {
            const lock = await env.navigator.wakeLock.request('screen');
            if (screenWanted()) {
                sentinel = lock;
                lock.addEventListener('release', () => {
                    if (sentinel === lock) {
                        sentinel = null;
                    }
                });
            } else {
                await lock.release();
            }
        } catch (error) {
            // For example a low battery, or Safari without a tap: the timers still count.
            env.warn('RSipe could not keep the screen on.', error);
        } finally {
            requesting = false;
        }
    }

    // Cooking mode is idle when the last touch or key press is 30 minutes ago. The check runs at that
    // time, and again for the rest when the last touch was later than the timer was set for.
    function checkIdle() {
        idleTimer = null;
        if (!cookingOpen || cookingIdle) {
            return;
        }
        const left = lastTouchAt + cookingIdleMs - env.now();
        if (left > 0) {
            idleTimer = env.setTimeout(checkIdle, left);
            return;
        }
        cookingIdle = true;
        syncScreenLock();
    }

    // A touch or key press in cooking mode. It moves the idle time on. After the idle time it takes the
    // lock again, and after a refusal (Safari without a tap, a low battery) it asks again.
    // Every pointerup, pointercancel and key press asks, and a pointerdown asks only for a mouse. A
    // pointercancel is a scroll, which Safari may refuse until the next tap. A touch's pointerdown is
    // not yet a tap for Safari: a request started there could still be pending at pointerup and make
    // the request inside the tap skip.
    function onActivity(event) {
        if (!cookingOpen) {
            return;
        }
        lastTouchAt = env.now();
        if (event.type === 'pointerdown' && event.pointerType !== 'mouse') {
            return;
        }
        if (cookingIdle) {
            cookingIdle = false;
            if (idleTimer === null) {
                idleTimer = env.setTimeout(checkIdle, cookingIdleMs);
            }
        }
        syncScreenLock();
    }

    return {
        // Called once when .NET loads this module. onVisible runs each time the app comes back to the
        // foreground: .NET looks at the clock then, and the lock is taken again.
        init(onVisible) {
            env.document.addEventListener('visibilitychange', () => {
                if (env.document.visibilityState === 'visible') {
                    // The page may have waited hidden for longer than the idle time.
                    if (cookingOpen && env.now() - lastTouchAt >= cookingIdleMs) {
                        cookingIdle = true;
                    }
                    syncScreenLock();
                    onVisible();
                }
            });
            // pointercancel ends a touch that became a scroll or a pinch: no tap, so no pointerup.
            for (const type of ['pointerdown', 'pointerup', 'pointercancel', 'keydown']) {
                env.document.addEventListener(type, onActivity, true);
            }
        },

        // Called inside the tap that starts a timer: a browser only wakes the audio, and Safari only
        // gives the first wake lock, after a tap. audioSession 'playback' keeps an iPhone's silent
        // switch from muting the timer.
        arm() {
            try {
                if (env.navigator.audioSession) {
                    env.navigator.audioSession.type = 'playback';
                }
            } catch (error) {
                env.warn('RSipe could not set the audio session.', error);
            }
            ensureAudio();
        },

        // .NET says whether a timer that ends within the hour is running: the screen stays on then.
        holdScreen(wanted) {
            timersWantScreen = wanted;
            return syncScreenLock();
        },

        // Cooking mode opened (true) or closed (false). While it is open the screen stays on, until
        // 30 minutes pass without a touch or key press. A running timer that ends within the hour keeps
        // the lock through holdScreen, whatever cooking mode does. Call it inside the tap that opens
        // cooking mode, so Safari gives the first lock.
        cooking(open) {
            if (open === cookingOpen) {
                return syncScreenLock();
            }
            cookingOpen = open;
            cookingIdle = false;
            lastTouchAt = env.now();
            if (idleTimer !== null) {
                env.clearTimeout(idleTimer);
                idleTimer = null;
            }
            if (open) {
                idleTimer = env.setTimeout(checkIdle, cookingIdleMs);
            }
            return syncScreenLock();
        },

        // A timer ended: chime and vibrate now, and again every few seconds until silence(key) or 1 minute
        // after endedAtMs. An end that is a minute or more ago chimes once.
        ring(key, endedAtMs) {
            const now = env.now();
            const until = endedAtMs + ringForMs;
            if (until > now) {
                ringing.set(key, until);
            }
            if (now - lastChimeAt > sameChimeMs) {
                chime();
            }
            if (ringing.size > 0 && chimeTimer === null) {
                chimeTimer = env.setTimeout(nextChime, chimeEveryMs);
            }
        },

        // A tap on a row of the timers bar opens the recipe at that step: scrolls the step's card to
        // the middle of the window once the page has drawn it.
        scrollTo(id) {
            env.document.getElementById(id)?.scrollIntoView({ block: 'center' });
        },

        // Stop was tapped for a timer.
        silence(key) {
            ringing.delete(key);
            if (ringing.size === 0) {
                if (chimeTimer !== null) {
                    env.clearTimeout(chimeTimer);
                    chimeTimer = null;
                }
                if (typeof env.navigator.vibrate === 'function') {
                    try {
                        env.navigator.vibrate(0);
                    } catch {
                        // Nothing to cancel.
                    }
                }
            }
        },

        // What the browser side holds now, for the tools that check a run.
        status() {
            return {
                audioState: audio?.state ?? null,
                ringing: ringing.size,
                screenHeld: sentinel !== null,
                screenWanted: screenWanted(),
                cookingOpen,
                cookingIdle,
                ...counts,
            };
        },
    };
}

const timers = create({
    get document() { return globalThis.document; },
    get navigator() { return globalThis.navigator; },
    get AudioContext() { return globalThis.AudioContext ?? globalThis.webkitAudioContext; },
    setTimeout: (callback, milliseconds) => globalThis.setTimeout(callback, milliseconds),
    clearTimeout: id => globalThis.clearTimeout(id),
    now: () => Date.now(),
    warn: (...args) => console.warn(...args),
});

export const { init, arm, holdScreen, cooking, ring, scrollTo, silence, status } = timers;
