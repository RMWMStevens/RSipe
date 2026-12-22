(() => {
    'use strict';

    const printNoticeDelayMs = 1000;
    const reminderRenewDelayMs = 10000;
    const appTitle = document.title;

    function readStorage(key) {
        try {
            return window.localStorage.getItem(key);
        } catch (error) {
            console.warn('RSipe could not read localStorage.', key, error);
            return null;
        }
    }

    function writeStorage(key, value) {
        try {
            window.localStorage.setItem(key, value);
            return true;
        } catch (error) {
            console.warn('RSipe could not write localStorage.', key, error);
            return false;
        }
    }

    function removeStorage(key) {
        try {
            window.localStorage.removeItem(key);
            return true;
        } catch (error) {
            console.warn('RSipe could not write localStorage.', key, error);
            return false;
        }
    }

    const languageKey = 'rsipe.language';
    let languageChoice = validLanguage(readStorage(languageKey));

    function validLanguage(value) {
        return value === 'nl' || value === 'en' ? value : null;
    }

    function deviceLanguage() {
        const languages = navigator.languages?.length ? navigator.languages : [navigator.language];
        const preferred = languages.find(language => /^(nl|en)(-|$)/i.test(language)) ?? 'en';
        return preferred.slice(0, 2).toLowerCase();
    }

    document.documentElement.lang = languageChoice ?? deviceLanguage();

    const themeKey = 'rsipe.theme';
    const themeColors = { dark: '#232323', light: '#f8f8f8' };
    const darkDevice = typeof window.matchMedia === 'function' ? window.matchMedia('(prefers-color-scheme: dark)') : null;
    let themeChoice = validTheme(readStorage(themeKey));

    function validTheme(value) {
        return value === 'light' || value === 'dark' ? value : null;
    }

    function deviceTheme() {
        return darkDevice && !darkDevice.matches ? 'light' : 'dark';
    }

    function applyTheme() {
        const theme = themeChoice ?? deviceTheme();
        document.documentElement.dataset.theme = theme;
        document.querySelector('meta[name="theme-color"]')?.setAttribute('content', themeColors[theme]);
    }

    applyTheme();
    darkDevice?.addEventListener('change', () => {
        if (!themeChoice) {
            applyTheme();
        }
    });

    function callDotNet(listener, method, ...args) {
        listener.invokeMethodAsync(method, ...args).catch(error => console.error(`RSipe: ${method} failed.`, error));
    }

    async function openShareSheet(data) {
        try {
            await navigator.share(data);
            return true;
        } catch (error) {
            if (error?.name === 'AbortError') {
                return true;
            }
            console.warn('RSipe could not open the share sheet.', error);
            return false;
        }
    }

    const maxReports = 10;
    const versionTimeoutMs = 1000;
    const maxMessageLength = 1000;
    const maxStackLength = 8000;
    const maxPathLength = 300;
    const reportedErrors = new Set();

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
                    path: window.location.pathname.slice(0, maxPathLength),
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
    window.addEventListener('unhandledrejection', event => reportThrown('rejection', event.reason));

    document.addEventListener('contextmenu', event => {
        const target = event.target;
        if (target instanceof Element
            && (target.closest('a[href], img') || window.getComputedStyle(target).getPropertyValue('--press-control'))) {
            event.preventDefault();
        }
    });

    function currentAddress() {
        return window.location.href.split('#')[0];
    }

    function withPrevious(state, previous) {
        return state !== null && typeof state === 'object' && previous !== null ? { ...state, rsipePrevious: previous } : state;
    }

    const editorAddress = /\/recipes\/(new|\d+\/edit)(\/|$)/;

    function isEditorAddress(url) {
        try {
            return editorAddress.test(new URL(url, window.location.href).pathname);
        } catch {
            return false;
        }
    }

    function withEditor(state, url, pushing) {
        if (state === null || typeof state !== 'object' || !isEditorAddress(url ?? window.location.href)) {
            return state;
        }

        const current = window.history.state;
        const known = isEditorAddress(window.location.href) ? current?.rsipeEditor : undefined;
        const before = current?.rsipePrevious ?? null;
        if (pushing) {
            if (!isEditorAddress(window.location.href)) {
                return { ...state, rsipeEditor: { depth: 1, before: currentAddress() } };
            }
            return { ...state, rsipeEditor: { depth: (known?.depth ?? 1) + 1, before: known ? known.before : before } };
        }
        return { ...state, rsipeEditor: known ?? { depth: 1, before } };
    }

    const pushState = window.history.pushState;
    const replaceState = window.history.replaceState;
    window.history.pushState = function (state, unused, url) {
        pushState.call(window.history, withEditor(withPrevious(state, currentAddress()), url, true), unused, url);
    };
    window.history.replaceState = function (state, unused, url) {
        replaceState.call(window.history, withEditor(withPrevious(state, window.history.state?.rsipePrevious ?? null), url, false), unused, url);
    };

    window.addEventListener('click', event => {
        if (event.target instanceof Element && event.target.closest('button[aria-disabled="true"], input[aria-disabled="true"]')) {
            event.preventDefault();
            event.stopPropagation();
        }
    }, true);

    window.addEventListener('change', event => {
        const target = event.target;
        if (target instanceof Element && target.matches('select[aria-disabled="true"]')) {
            const kept = target.querySelector('option[selected]');
            if (kept) {
                target.value = kept.value;
            }
            event.stopPropagation();
        }
    }, true);

    if (window.history.state?.userState === 'popup-menu') {
        window.history.back();
    }

    const installClosedKey = 'rsipe.install-closed';
    let installEvent = null;
    let installListener = null;
    let installClosed = false;

    function closeInstallOffer() {
        installClosed = true;
        writeStorage(installClosedKey, '1');
    }

    function installOffer() {
        if (!/Android/.test(navigator.userAgent)
            || !window.matchMedia?.('(display-mode: browser)').matches
            || installClosed
            || readStorage(installClosedKey)) {
            return '';
        }
        return installEvent ? 'prompt' : 'menu';
    }

    function tellInstallOffer() {
        if (installListener) {
            callDotNet(installListener, 'OnInstallOffer', installOffer());
        }
    }

    window.addEventListener('beforeinstallprompt', event => {
        event.preventDefault();
        installEvent = event;
        tellInstallOffer();
    });
    window.addEventListener('appinstalled', () => {
        installEvent = null;
        closeInstallOffer();
        tellInstallOffer();
    });

    let fullScreenListener = null;

    function leaveFullScreen() {
        if (document.fullscreenElement) {
            document.exitFullscreen().catch(error => console.warn('RSipe could not leave full screen.', error));
        }
    }

    if (readStorage('rsipe.reminder') || readStorage('rsipe.invites')) {
        setTimeout(() => import('./push.js')
            .then(push => push.refresh())
            .catch(error => console.warn('RSipe could not renew the push settings.', error)), reminderRenewDelayMs);
    }

    window.rsipe = {
        language() {
            return document.documentElement.lang;
        },

        languageChoice: {
            choice() {
                return languageChoice ?? 'system';
            },
            device: deviceLanguage,
            choose(choice) {
                const picked = validLanguage(choice);
                const kept = picked ? writeStorage(languageKey, picked) : removeStorage(languageKey);
                if (kept) {
                    languageChoice = picked;
                }
                return kept;
            },
        },

        markStart(milliseconds) {
            document.documentElement.dataset.startTime = String(Math.round(milliseconds));
        },

        focus(selector) {
            document.querySelector(selector)?.focus();
        },

        // For a control that takes the place of the one that had the focus: moves it only when nothing has it, so a user
        // who went on to another field stays there, and without a scroll.
        focusIfLost(selector) {
            if (document.activeElement === document.body) {
                document.querySelector(selector)?.focus({ preventScroll: true });
            }
        },

        // For Components/OfflineGate.razor, which hides its content while offline: the focus is never lost unseen.
        gate: {
            kept: null,
            hid(reason) {
                // A modal dialog in a hidden part would still block the rest of the page.
                document.querySelectorAll('.offline-gate[hidden] dialog[open]').forEach(dialog => dialog.close());
                const active = document.activeElement;
                if (active === document.body || active?.closest('[hidden]')) {
                    this.kept = active;
                    reason.focus({ preventScroll: true });
                }
            },
            // The reason is gone, and with it the focus: it goes back to where it was, else to the page's title.
            shown() {
                const kept = this.kept;
                // In a part inside another one the element can still be hidden: that part's gate calls again.
                if (!kept || kept.closest('[hidden]'))
                    return;

                this.kept = null;
                if (document.activeElement === document.body) {
                    const target = kept.isConnected && kept !== document.body ? kept : document.querySelector('h1[tabindex]');
                    target?.focus({ preventScroll: target !== kept });
                }
            },
        },

        storage: {
            get: readStorage,
            set: writeStorage,
        },

        history: {
            previous() {
                return window.history.state?.rsipePrevious ?? null;
            },

            editorDepth() {
                return window.history.state?.rsipeEditor?.depth ?? 0;
            },

            editorBefore() {
                return window.history.state?.rsipeEditor?.before ?? null;
            },

            goAndWait(delta) {
                return new Promise(resolve => {
                    const finish = moved => {
                        window.removeEventListener('popstate', onMove);
                        clearTimeout(timer);
                        if (!moved) {
                            console.warn(`history.go(${delta}) made no move within 1 s.`);
                        }
                        resolve(moved);
                    };
                    const onMove = () => finish(true);
                    const timer = setTimeout(() => finish(false), 1000);
                    window.addEventListener('popstate', onMove);
                    window.history.go(delta);
                });
            },

            entryState() {
                const state = window.history.state?.userState;
                return typeof state === 'string' ? state : null;
            },
        },

        zoomedIn() {
            return (window.visualViewport?.scale ?? 1) > 1.01;
        },

        today() {
            const now = new Date();
            const pad = number => String(number).padStart(2, '0');
            return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
        },

        theme: {
            choice() {
                return themeChoice ?? 'system';
            },
            device: deviceTheme,
            choose(choice) {
                themeChoice = validTheme(choice);
                applyTheme();
                if (themeChoice) {
                    writeStorage(themeKey, themeChoice);
                } else {
                    removeStorage(themeKey);
                }
            },
        },

        print: {
            setTitle(title) {
                document.title = title || appTitle;
            },
            start() {
                if (navigator.standalone !== true) {
                    window.print();
                    return Promise.resolve(true);
                }

                let started = false;
                const onBeforePrint = () => {
                    started = true;
                };
                window.addEventListener('beforeprint', onBeforePrint);
                window.print();
                return new Promise(resolve => setTimeout(() => {
                    window.removeEventListener('beforeprint', onBeforePrint);
                    resolve(started);
                }, printNoticeDelayMs));
            },
        },

        dialog: {
            show(id) {
                const dialog = document.getElementById(id);
                if (dialog && !dialog.open) {
                    dialog.showModal();
                }
            },
            close(id) {
                document.getElementById(id)?.close();
            },
        },

        share: {
            canShare() {
                return typeof navigator.share === 'function';
            },
            send(title, url) {
                return openShareSheet({ title, url });
            },
            sendText(title, text) {
                return openShareSheet({ title, text });
            },
            async copy(text, selectId) {
                try {
                    await navigator.clipboard.writeText(text);
                    return true;
                } catch (error) {
                    console.warn('RSipe could not copy to the clipboard.', error);
                    document.getElementById(selectId)?.select();
                    return false;
                }
            },
            select(id) {
                document.getElementById(id)?.select();
            },
        },

        visibility: {
            hidden() {
                return document.visibilityState === 'hidden';
            },

            subscribe(listener) {
                document.addEventListener('visibilitychange', () => {
                    if (document.visibilityState === 'visible') {
                        callDotNet(listener, 'OnVisibleAsync');
                    }
                });
                // The browser's own connection events: offline marks the app offline at once, online asks the
                // health (only a 200 marks it online again, so a captive portal's answer does not).
                window.addEventListener('offline', () => callDotNet(listener, 'OnBrowserOfflineAsync'));
                window.addEventListener('online', () => callDotNet(listener, 'OnBrowserOnlineAsync'));
            },
        },

        wide: {
            subscribe(listener) {
                const query = window.matchMedia?.('screen and (min-width: 840px) and (min-height: 480px)');
                if (!query) {
                    return false;
                }
                query.addEventListener('change', () => callDotNet(listener, 'OnChanged', query.matches));
                return query.matches;
            },
        },

        fullscreen: {
            subscribe(listener) {
                if (!document.fullscreenEnabled
                    || (window.matchMedia?.('(display-mode: fullscreen)').matches && !document.fullscreenElement)) {
                    return false;
                }
                fullScreenListener = () => callDotNet(listener, 'OnFullScreenChange', Boolean(document.fullscreenElement));
                document.addEventListener('fullscreenchange', fullScreenListener);
                return true;
            },
            toggle() {
                if (document.fullscreenElement) {
                    leaveFullScreen();
                } else {
                    document.documentElement.requestFullscreen()
                        .catch(error => console.warn('RSipe could not start full screen.', error));
                }
            },
            release() {
                if (fullScreenListener) {
                    document.removeEventListener('fullscreenchange', fullScreenListener);
                    fullScreenListener = null;
                }
                leaveFullScreen();
            },
        },

        install: {
            subscribe(listener) {
                installListener = listener;
                return installOffer();
            },
            async prompt() {
                const event = installEvent;
                installEvent = null;
                try {
                    await event?.prompt();
                    if ((await event?.userChoice)?.outcome === 'accepted') {
                        closeInstallOffer();
                    }
                } catch (error) {
                    console.warn('RSipe could not open the install dialog.', error);
                }
                tellInstallOffer();
            },
            close() {
                closeInstallOffer();
                tellInstallOffer();
            },
        },

        errors: {
            report(kind, message, stack) {
                reportError(kind, message, stack);
            },
        },
    };
})();
