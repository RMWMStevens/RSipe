// App updates (docs/features/app-updates.md): registers the service worker, notices a new version that
// waits, and applies it by itself when that cannot disturb anyone. Otherwise the update banner stays
// (Layout/UpdateBanner.razor) and a tap applies it. Loaded in the head after app.js, which makes
// window.rsipe, so the worker registers while .NET starts. tests/js/update.test.mjs tests it.
//
// A waiting version applies by itself when two things hold. First, either the app just started and
// nobody has touched it yet (the early window), or the page went to the background. Second, a reload
// would lose and disturb nothing (isSafeToReload).
(() => {
    'use strict';

    const scope = '/app/';
    // How long after the start a new version may still reload the app if nothing was touched.
    const earlyWindowMs = 10000;
    // At most one automatic apply per tab in this time: a version that never takes over cannot loop.
    const applyGapMs = 60000;
    // How long a page stays hidden before it applies a version that waits (see the visibilitychange handler).
    const hiddenApplyDelayMs = 1000;
    // How long an automatic apply may take before the banner shows. A late takeover still reloads the
    // page. In one phone run (Zenfone 9, 15 Dec 2026) the takeover and the new page's start took under 20 ms.
    const takeoverWaitMs = 5000;
    const appliedAtKey = 'rsipe.update-applied-at';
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
    let writesInFlight = 0;
    // 'tap' or 'auto' from the moment the waiting worker is told to take over, until the page reloads.
    let applyMode = null;
    // The new worker took over, but an automatic reload was not safe at that moment.
    let reloadDue = false;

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

    function endEarlyWindow() {
        earlyWindowOpen = false;
        inputEvents.forEach(type => window.removeEventListener(type, endEarlyWindow, true));
    }

    inputEvents.forEach(type => window.addEventListener(type, endEarlyWindow, { capture: true, passive: true }));
    setTimeout(endEarlyWindow, earlyWindowMs);

    function storedValue(storage, key) {
        try {
            return window[storage].getItem(key);
        } catch {
            return null;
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

    function appliedRecently() {
        const appliedAt = Number(storedValue('sessionStorage', appliedAtKey));
        return Number.isFinite(appliedAt) && Date.now() - appliedAt < applyGapMs;
    }

    function rememberApply() {
        try {
            window.sessionStorage.setItem(appliedAtKey, String(Date.now()));
        } catch (error) {
            console.warn('RSipe could not write sessionStorage.', error);
        }
    }

    function showBanner() {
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
        rememberApply();
        waitingWorker.postMessage({ type: 'APPLY_IF_ALONE' });
        // A worker that never answers (it stopped, or a rolled-back version does not know the message) leaves the banner.
        setTimeout(() => {
            if (applyMode === 'auto') {
                showBanner();
            }
        }, takeoverWaitMs);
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
            window.location.reload();
            return;
        }
        applyWhenAllowed();
    }

    function onControllerChange() {
        if (applyMode === 'tap' || (applyMode === 'auto' && isSafeToReload())) {
            window.location.reload();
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
                    window.location.reload();
                    return;
                }
                applyMode = 'tap';
                waitingWorker.postMessage({ type: 'SKIP_WAITING' });
            },
        },
    });
})();
