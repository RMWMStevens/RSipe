// Browser features .NET can't reach by itself: the service worker, localStorage, when the app comes
// back to the foreground, and the language picked from the browser. Loaded in the head, before
// Blazor, so the worker registers while .NET starts.
(() => {
    'use strict';

    const scope = '/app/';
    let waitingWorker = null;
    let updateListener = null;
    let updateRequested = false;

    // The UI text is Dutch for a Dutch browser and English for any other, as in the resource files.
    // Same rule as the landing page on / (PrefersDutch in LandingPageExtensions.cs): the first language
    // in the browser's list that is Dutch or English decides, with a region counting as its language,
    // so German first and Dutch second gives Dutch. A list with neither gives English.
    // tests/js/app-language.test.mjs tests it.
    const languages = navigator.languages?.length ? navigator.languages : [navigator.language];
    const preferred = languages.find(language => /^(nl|en)(-|$)/i.test(language)) ?? 'en';
    document.documentElement.lang = preferred.slice(0, 2).toLowerCase();

    // Calls a [JSInvokable] method of .NET. A failure shows in the console with the method's name,
    // instead of as an unhandled rejection.
    function callDotNet(listener, method) {
        listener.invokeMethodAsync(method).catch(error => console.error(`RSipe: ${method} failed.`, error));
    }

    // Error reports (docs/features/logging.md): each uncaught error, unhandled rejected promise and
    // unhandled .NET error goes to the API once per start, at most 10 per start. The API logs it, so
    // it reaches the server's logs. Nothing runs for it until an error happens.
    const maxReports = 10;
    const versionTimeoutMs = 1000;
    // The API's limits (ClientErrorEndpoints.cs): longer text is cut here, so the body stays under 16 KB.
    const maxMessageLength = 1000;
    const maxStackLength = 8000;
    const reportedErrors = new Set();

    // The app's version, from .NET when it runs; null when .NET has not started or doesn't answer.
    function clientVersion() {
        const timeout = new Promise(resolve => setTimeout(() => resolve(null), versionTimeoutMs));
        const version = Promise.resolve()
            .then(() => window.DotNet.invokeMethodAsync('RSipe.Client', 'ClientVersion'))
            .catch(() => null);
        return Promise.race([version, timeout]);
    }

    function reportError(kind, message, stack) {
        const key = `${kind}\n${message}\n${stack}`;
        if (reportedErrors.has(key) || reportedErrors.size >= maxReports) {
            return;
        }
        reportedErrors.add(key);

        clientVersion()
            .then(version => fetch('/api/v1/client-errors', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    kind,
                    message: String(message).slice(0, maxMessageLength),
                    stack: stack ? String(stack).slice(0, maxStackLength) : null,
                    version,
                    path: window.location.pathname,
                }),
                keepalive: true,
            }))
            .then(response => {
                if (!response.ok) {
                    console.warn(`RSipe could not report an error: the API answered ${response.status}.`);
                }
            })
            .catch(error => console.warn('RSipe could not report an error.', error));
    }

    function reportThrown(kind, thrown, fallbackStack) {
        const message = thrown instanceof Error ? `${thrown.name}: ${thrown.message}` : String(thrown);
        reportError(kind, message, (thrown instanceof Error && thrown.stack) || fallbackStack || null);
    }

    window.addEventListener('error', event =>
        reportThrown('error', event.error ?? event.message, `${event.filename}:${event.lineno}:${event.colno}`));
    // Also a start where .NET fails to load: Blazor 10 leaves "Failed to start platform" unhandled.
    window.addEventListener('unhandledrejection', event => reportThrown('rejection', event.reason));

    function announceUpdate(worker) {
        waitingWorker = worker;
        if (updateListener) {
            callDotNet(updateListener, 'OnUpdateReady');
        }
    }

    function watchForUpdates(registration) {
        // A waiting worker while another one controls the page is a new version.
        if (registration.waiting && navigator.serviceWorker.controller) {
            announceUpdate(registration.waiting);
        }

        registration.addEventListener('updatefound', () => {
            const installing = registration.installing;
            if (!installing) {
                return;
            }
            installing.addEventListener('statechange', () => {
                if (installing.state === 'installed' && navigator.serviceWorker.controller) {
                    announceUpdate(installing);
                }
            });
        });

        // An app left open on a phone only checks for a new worker on navigation, so check
        // again each time it comes back to the foreground.
        document.addEventListener('visibilitychange', () => {
            if (document.visibilityState === 'visible') {
                registration.update().catch(error => console.warn('RSipe could not check for a new version.', error));
            }
        });
    }

    if ('serviceWorker' in navigator) {
        // Reload once the new worker has taken over, but only after a tap on the banner.
        navigator.serviceWorker.addEventListener('controllerchange', () => {
            if (updateRequested) {
                updateRequested = false;
                window.location.reload();
            }
        });

        navigator.serviceWorker.register('service-worker.js', { scope, updateViaCache: 'none' })
            .then(watchForUpdates)
            .catch(error => console.warn('RSipe runs without offline use: the service worker did not register.', error));
    }

    window.rsipe = {
        // The language picked above, for the .NET culture (AppCulture.cs).
        language() {
            return document.documentElement.lang;
        },

        // Called by .NET once, at the first render: the tools that measure a start read it here.
        markStart(milliseconds) {
            document.documentElement.dataset.startTime = String(Math.round(milliseconds));
        },

        storage: {
            // Private mode or full: the app runs without its cache.
            get(key) {
                try {
                    return window.localStorage.getItem(key);
                } catch (error) {
                    console.warn('RSipe could not read localStorage.', key, error);
                    return null;
                }
            },
            set(key, value) {
                try {
                    window.localStorage.setItem(key, value);
                } catch (error) {
                    console.warn('RSipe could not write localStorage.', key, error);
                }
            },
        },

        visibility: {
            // Called by .NET once: the app checks the API again each time it comes back to the foreground.
            subscribe(listener) {
                document.addEventListener('visibilitychange', () => {
                    if (document.visibilityState === 'visible') {
                        callDotNet(listener, 'OnVisibleAsync');
                    }
                });
            },
        },

        update: {
            // Called by .NET once the banner is on screen; a worker that waits already is announced at once.
            subscribe(listener) {
                updateListener = listener;
                if (waitingWorker) {
                    callDotNet(listener, 'OnUpdateReady');
                }
            },
            apply() {
                if (!waitingWorker) {
                    return;
                }
                // A tap in another window of the app activated this worker already, so no
                // controllerchange will follow here.
                if (waitingWorker.state !== 'installed') {
                    window.location.reload();
                    return;
                }
                updateRequested = true;
                waitingWorker.postMessage({ type: 'SKIP_WAITING' });
            },
        },

        errors: {
            // Called by .NET for each unhandled .NET error (Services/ClientErrorLogger.cs).
            report(kind, message, stack) {
                reportError(kind, message, stack);
            },
        },
    };
})();
