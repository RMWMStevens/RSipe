// App updates (docs/features/app-updates.md): registers the service worker, notices a new version that
// waits, and applies it by itself when that cannot disturb anyone. Otherwise the update banner stays
// (Layout/UpdateBanner.razor) and a tap applies it. Loaded in the head after app.js, which makes
// window.rsipe, so the worker registers while .NET starts. tests/js/update.test.mjs tests it.
//
// A waiting version applies by itself when two things hold. First, either the app just started and
// nobody has touched it yet (the early window), or the page went to the background. Second, a reload
// would lose and disturb nothing (isSafeToReload).
//
// So a reload does not look like a crash, an update says so: an "updating" bar before a reload that someone
// can see, "Updating…" under the start animation after it, and an "updated" bar once the new version has
// drawn its first screen. UpdateBanner.razor draws the bars; the caption is in index.html.
(() => {
    'use strict';

    const scope = '/app/';
    // How long after the start a new version may still reload the app if nothing was touched.
    const earlyWindowMs = 10000;
    // At most one automatic apply per tab in this time: a version that never takes over cannot loop.
    const applyGapMs = 60000;
    // How long a page stays hidden before it applies a version that waits (see the visibilitychange handler).
    const hiddenApplyDelayMs = 1000;
    // How long a takeover may take, after an automatic apply or a tap, before the banner (or, after a tap,
    // the button) shows again. A late takeover still reloads the page. In one phone run (Zenfone 9, 15 Dec 2026) the takeover and the new page's start took under 20 ms.
    const takeoverWaitMs = 5000;
    // How long the "updating" bar shows before an automatic apply that someone can see.
    const updatingNoticeMs = 1000;
    // How long the "updated" bar shows once the new version has drawn its first screen and the page is visible.
    const updatedNoticeMs = 3000;
    const appliedAtKey = 'rsipe.update-applied-at';
    // Set just before a reload for an update, read once at the next start: the caption says "Updating…" and the "updated" bar follows.
    const updateReloadKey = 'rsipe.update-reload';
    const updateReloadMaxAgeMs = 60000;
    // What the user starts doing in the app.
    const inputEvents = ['pointerdown', 'keydown', 'wheel'];
    // Pages that keep what was typed in memory only: the same marks as the pull-to-refresh block in css/step-timers-and-cooking-mode.css.
    const busyPageSelector = '.cook, .sign-in-form, .no-pull-refresh';
    // The step timers kept on the device (Services/StepTimerService.cs): "v2" alone means none.
    const timersKey = 'rsipe.timers';
    const noTimersText = /^v\d+$/;

    let waitingWorker = null;
    let updateListener = null;
    let hiddenTimer = null;
    let earlyWindowOpen = true;
    // The user did something (an input event) since the load.
    let touched = false;
    let writesInFlight = 0;
    // 'tap' or 'auto' from the moment the waiting worker is told to take over, until the page reloads.
    let applyMode = null;
    // The new worker took over, but an automatic reload was not safe at that moment.
    let reloadDue = false;
    // The bar that shows now: 'updating', 'updated' or '' (UpdateBanner.razor draws it).
    let notice = '';
    // This start follows a reload for an update, and its "updated" bar has not started yet.
    let updatedPending = false;
    // The page was hidden when the "updated" bar was due: it starts when the page is visible again.
    let updatedWaitsForVisible = false;

    // Counts the calls that change data (save, upload, import) that have not answered yet: a reload would cut them off.
    const nativeFetch = window.fetch;
    if (typeof nativeFetch === 'function') {
        window.fetch = (input, init) => {
            const method = (init?.method ?? input?.method ?? 'GET').toUpperCase();
            const request = nativeFetch.call(window, input, init);
            if (method !== 'GET' && method !== 'HEAD') {
                writesInFlight++;
                const done = () => { writesInFlight--; };
                request.then(done, done);
            }
            return request;
        };
    }

    // The first input ends the early window, and it counts as a touch for as long as the page lives: an
    // "updating" bar that spans the 10 s mark must still see a touch after them.
    function onInput() {
        earlyWindowOpen = false;
        touched = true;
        inputEvents.forEach(type => window.removeEventListener(type, onInput, true));
    }

    inputEvents.forEach(type => window.addEventListener(type, onInput, { capture: true, passive: true }));
    setTimeout(() => { earlyWindowOpen = false; }, earlyWindowMs);

    function storedValue(storage, key) {
        try {
            return window[storage].getItem(key);
        } catch {
            return null;
        }
    }

    // Writes a sessionStorage key, or removes it for a null value. A browser that refuses is only logged.
    function writeStored(key, value) {
        try {
            if (value === null) {
                window.sessionStorage.removeItem(key);
            } else {
                window.sessionStorage.setItem(key, value);
            }
        } catch (error) {
            console.warn('RSipe could not write sessionStorage.', error);
        }
    }

    function hasTimers() {
        const text = storedValue('localStorage', timersKey);
        return Boolean(text) && !noTimersText.test(text);
    }

    // False when a reload would lose or disturb something: a page with memory-only input (the recipe
    // editor, cooking mode, sign-in and others), a step timer, or a call that changes data.
    function isSafeToReload() {
        return writesInFlight === 0 && !document.querySelector(busyPageSelector) && !hasTimers();
    }

    // Before the first paint (this script is in the head): a start that follows a reload for an update says so.
    // A flag that is older than a minute is a leftover (the reload landed on the down page): it says nothing.
    const reloadFlag = storedValue('sessionStorage', updateReloadKey);
    if (reloadFlag !== null) {
        writeStored(updateReloadKey, null);
        if (Date.now() - Number(reloadFlag) < updateReloadMaxAgeMs) {
            updatedPending = true;
            document.documentElement.dataset.updating = '';
        }
    }

    function appliedRecently() {
        const appliedAt = Number(storedValue('sessionStorage', appliedAtKey));
        return Number.isFinite(appliedAt) && Date.now() - appliedAt < applyGapMs;
    }

    function rememberApply() {
        writeStored(appliedAtKey, String(Date.now()));
    }

    function reloadForUpdate() {
        writeStored(updateReloadKey, String(Date.now()));
        window.location.reload();
    }

    function setNotice(kind) {
        notice = kind;
        if (updateListener) {
            updateListener.invokeMethodAsync('OnUpdateNotice', kind)
                .catch(error => console.error('RSipe: OnUpdateNotice failed.', error));
        }
    }

    // The banner replaces any bar, so a bar never hides the tap button when an apply did not happen.
    function showBanner() {
        notice = '';
        if (updateListener) {
            updateListener.invokeMethodAsync('OnUpdateReady')
                .catch(error => console.error('RSipe: OnUpdateReady failed.', error));
        }
    }

    // Starts the automatic apply when it is allowed. The new worker takes over only when this is the only
    // window of the app (service-worker.published.js); then controllerchange reloads the page. Only after
    // .NET subscribed: the banner is the fallback when the worker stays silent.
    function applyWhenAllowed() {
        if (!waitingWorker || !updateListener || applyMode || waitingWorker.state !== 'installed') {
            return;
        }
        if (!(earlyWindowOpen || document.visibilityState === 'hidden') || !isSafeToReload() || appliedRecently()) {
            return;
        }
        applyMode = 'auto';
        if (document.visibilityState === 'hidden') {
            postApply();
            return;
        }
        // A page that someone looks at says so for a moment first, so the reload does not look like a crash.
        // Something may have started in that moment (a touch, a busy page): check again. The end of the
        // 10 s is not a touch: a version that arrived at 9.5 s still applies.
        setNotice('updating');
        setTimeout(() => {
            if (!touched && isSafeToReload()) {
                postApply();
            } else {
                applyMode = null;
                showBanner();
            }
        }, updatingNoticeMs);
    }

    function postApply() {
        rememberApply();
        waitingWorker.postMessage({ type: 'APPLY_IF_ALONE' });
        // A worker that never answers (it stopped, or a rolled-back version does not know the message) leaves the banner.
        setTimeout(() => {
            if (applyMode === 'auto') {
                showBanner();
            }
        }, takeoverWaitMs);
    }

    // The "updated" bar: 3 s, from the moment the page is visible, so a user who was away sees it on return.
    function announceUpdated() {
        updatedPending = false;
        if (document.visibilityState !== 'visible') {
            updatedWaitsForVisible = true;
            return;
        }
        setNotice('updated');
        setTimeout(() => {
            if (notice === 'updated') {
                setNotice('');
            }
        }, updatedNoticeMs);
    }

    // A new version is ready. It applies by itself or, when it may not, the banner shows. Both wait
    // until .NET has rendered and subscribed (rsipe.update.subscribe): the banner needs it, and the
    // banner then does not flash before an automatic reload.
    function decide() {
        if (!waitingWorker || !updateListener) {
            return;
        }
        applyWhenAllowed();
        if (!applyMode) {
            showBanner();
        }
    }

    function onWaiting(worker) {
        waitingWorker = worker;
        decide();
    }

    function onPageHidden() {
        if (reloadDue && isSafeToReload()) {
            reloadForUpdate();
            return;
        }
        applyWhenAllowed();
    }

    function onControllerChange() {
        if (applyMode === 'tap' || (applyMode === 'auto' && isSafeToReload())) {
            reloadForUpdate();
        } else if (applyMode === 'auto') {
            // Something started since the apply: the page reloads when it goes to the background, or at a tap.
            reloadDue = true;
            applyMode = null;
            showBanner();
        }
    }

    function watchForUpdates(registration) {
        // A waiting worker while another one controls the page is a new version.
        if (registration.waiting && navigator.serviceWorker.controller) {
            onWaiting(registration.waiting);
        }

        registration.addEventListener('updatefound', () => {
            const installing = registration.installing;
            if (!installing) {
                return;
            }
            installing.addEventListener('statechange', () => {
                if (installing.state === 'installed' && navigator.serviceWorker.controller) {
                    onWaiting(installing);
                }
            });
        });

        document.addEventListener('visibilitychange', () => {
            clearTimeout(hiddenTimer);
            if (document.visibilityState === 'visible') {
                if (updatedWaitsForVisible) {
                    updatedWaitsForVisible = false;
                    announceUpdated();
                }
                // An app left open on a phone only checks for a new worker on navigation, so check
                // again each time it comes back to the foreground.
                registration.update().catch(error => console.warn('RSipe could not check for a new version.', error));
            } else {
                // A page that unloads (a reload, a link to another page) also goes hidden first. Not
                // documented, seen in local runs in Chrome (2026-12-14): a worker told to take over at that
                // moment never took over after that, not even at a tap on the banner. The timer is gone
                // when the page unloads, so only a page that stays alive in the background applies.
                hiddenTimer = setTimeout(onPageHidden, hiddenApplyDelayMs);
            }
        });
    }

    if ('serviceWorker' in navigator) {
        navigator.serviceWorker.addEventListener('controllerchange', onControllerChange);
        // The worker refuses an automatic apply while another window of the app is open.
        navigator.serviceWorker.addEventListener('message', event => {
            if (event.data?.type === 'NOT_APPLIED' && applyMode === 'auto') {
                applyMode = null;
                showBanner();
            }
        });

        navigator.serviceWorker.register('service-worker.js', { scope, updateViaCache: 'none' })
            .then(watchForUpdates)
            .catch(error => console.warn('RSipe runs without offline use: the service worker did not register.', error));
    }

    Object.assign(window.rsipe, {
        update: {
            // Called by .NET once the banner is on screen; a version that waits already is announced at once.
            subscribe(listener) {
                updateListener = listener;
                if (updatedPending) {
                    announceUpdated();
                }
                decide();
            },
            // A tap on the banner: applies whatever the page is doing, the user chose it.
            apply() {
                if (!waitingWorker) {
                    return;
                }
                // The worker took over already (a tap in another window, or an automatic apply that
                // waited for a safe moment), so no controllerchange will follow here.
                if (waitingWorker.state !== 'installed') {
                    reloadForUpdate();
                    return;
                }
                applyMode = 'tap';
                setNotice('updating');
                waitingWorker.postMessage({ type: 'SKIP_WAITING' });
                // No takeover: the button shows again. A late takeover still reloads (applyMode stays 'tap').
                setTimeout(() => {
                    if (applyMode === 'tap' && notice === 'updating') {
                        setNotice('');
                    }
                }, takeoverWaitMs);
            },
        },
    });
})();
