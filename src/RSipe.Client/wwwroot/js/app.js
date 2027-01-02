// Browser features .NET can't reach by itself: localStorage, error reports to the API, the start time,
// when the app comes back to the foreground, the language, the theme and style, where the main places are, the side a new
// page comes from, the recipe's name in the top bar, whether the page is zoomed in, printing, dialogs, the share sheet, the
// clipboard, full screen, whether the window is wide, the install offer, the history trail and the context menu of links,
// pictures and controls. Loaded in the head, before Blazor, so the theme is set before the first paint. The service worker
// and the app updates are in update.js.
(() => {
    'use strict';

    // How long a print has to show a beforeprint event, in an iPhone or iPad Home Screen app.
    const printNoticeDelayMs = 1000;
    // Well after the start, so renewing the freezer reminder or the notices costs the start nothing.
    const reminderRenewDelayMs = 10000;
    // The title of index.html: its <title> comes before this script.
    const appTitle = document.title;

    // localStorage throws in private mode, when it is full, or when the browser blocks it: the app
    // then runs without what it keeps there. The writes return whether they stored the value.
    function readStorage(key) {
        try {
            return window.localStorage.getItem(key);
        } catch (error) {
            console.warn('RSipe could not read localStorage.', key, error);
            return null;
        }
    }

    // A tab whose member is not the signed-in one reloads and writes nothing more, so what it holds in memory can't land
    // in another member's drafts, and it shows no drafts of a member who signed in elsewhere (docs/features/accounts.md).
    // The member is read from AccountStore's copy, which the tab that signs in or out writes first.
    // tests/js/app-account-tabs.test.mjs tests it.
    const accountKey = 'rsipe.account'; // secret-ok: the name of a localStorage entry
    let tabMember = memberOf(readStorage(accountKey));
    let leaving = false;

    // The member id of the copy, '' for an older copy without one, or null when nobody is signed in.
    function memberOf(account) {
        const lines = account?.split('\n');
        return lines?.[0] === 'in' ? (lines.length >= 4 ? lines[2] : '') : null;
    }

    // True, and a reload is on its way, when another tab signed this tab's member out or signed another one in, also
    // into a tab where nobody is signed in. A new name or role of the same member is not a change, and neither is an id
    // that an older copy lacks.
    function memberChanged() {
        if (!leaving) {
            const stored = memberOf(readStorage(accountKey));
            const same = stored === tabMember || (stored !== null && tabMember !== null && (!stored || !tabMember));
            if (!same) {
                leaving = true;
                window.location.reload();
            }
        }
        return leaving;
    }

    window.addEventListener('storage', event => {
        // A null key is a clear of the whole storage.
        if (event.key === accountKey || event.key === null) {
            memberChanged();
        }
    });

    function writeStorage(key, value) {
        if (memberChanged())
            return false;

        try {
            window.localStorage.setItem(key, value);
            if (key === accountKey) {
                tabMember = memberOf(value);
            }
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

    // The UI text is Dutch or English: the choice on the Settings page, or, with nothing stored, the
    // language of the browser. Set here, before the first paint, so <html lang>, "Preparing…" and the
    // .NET culture (AppCulture.cs) follow it from the start. A new pick applies at the next start,
    // because .NET reads the culture once. tests/js/app-language.test.mjs tests it.
    const languageKey = 'rsipe.language';
    let languageChoice = validLanguage(readStorage(languageKey));

    // 'nl' or 'en', or null for Device.
    function validLanguage(value) {
        return value === 'nl' || value === 'en' ? value : null;
    }

    // Same rule as the landing page on / (PrefersDutch in LandingPageExtensions.cs): the first language
    // in the browser's list that is Dutch or English decides, with a region counting as its language,
    // so German first and Dutch second gives Dutch. A list with neither gives English.
    function deviceLanguage() {
        const languages = navigator.languages?.length ? navigator.languages : [navigator.language];
        const preferred = languages.find(language => /^(nl|en)(-|$)/i.test(language)) ?? 'en';
        return preferred.slice(0, 2).toLowerCase();
    }

    document.documentElement.lang = languageChoice ?? deviceLanguage();

    // The theme: Light or Dark as picked on this device, or, with nothing stored, the same as the
    // device. The style: the look, the accent colour and the text size. All set here, before the first
    // paint, so the static shell shows in the right colours. css/app.css holds the palettes; data-theme,
    // data-look, data-accent and data-text on <html> pick one. tests/js/app-theme.test.mjs tests it.
    const themeKey = 'rsipe.theme';
    const lookKey = 'rsipe.look';
    const accentKey = 'rsipe.accent';
    const textSizeKey = 'rsipe.textSize';
    // The accents each look offers, its own first.
    const lookAccents = { calm: ['blue', 'green', 'plum', 'graphite'], ink: ['yellow', 'blue', 'green', 'plum'] };
    // The --bg of each palette in css/app.css, for the phone's status bar.
    const themeColors = { calm: { dark: '#101216', light: '#f2f4f7' }, ink: { dark: '#131313', light: '#f9f9f7' } };
    const darkDevice = typeof window.matchMedia === 'function' ? window.matchMedia('(prefers-color-scheme: dark)') : null;
    let themeChoice = validTheme(readStorage(themeKey));

    // 'light' or 'dark', or null for Device.
    function validTheme(value) {
        return value === 'light' || value === 'dark' ? value : null;
    }

    // Dark when the browser can't tell: the palette the manifest's colours match.
    function deviceTheme() {
        return darkDevice && !darkDevice.matches ? 'light' : 'dark';
    }

    // An unknown stored value reads as the default.
    function validLook(value) {
        return value === 'ink' ? 'ink' : 'calm';
    }

    function validTextSize(value) {
        return value === 'large' || value === 'larger' ? value : 'normal';
    }

    let lookChoice = validLook(readStorage(lookKey));
    // Kept as stored: an accent the look does not offer comes back with a look that does.
    let accentChoice = readStorage(accentKey);
    let textSizeChoice = validTextSize(readStorage(textSizeKey));

    // The accent the look shows: the kept one when the look offers it, else the look's own.
    function shownAccent() {
        const offered = lookAccents[lookChoice];
        return offered.includes(accentChoice) ? accentChoice : offered[0];
    }

    function applyTheme() {
        const theme = themeChoice ?? deviceTheme();
        const data = document.documentElement.dataset;
        data.theme = theme;
        data.look = lookChoice;
        const accent = shownAccent();
        if (accent === lookAccents[lookChoice][0]) {
            delete data.accent;
        } else {
            data.accent = accent;
        }
        if (textSizeChoice === 'normal') {
            delete data.text;
        } else {
            data.text = textSizeChoice;
        }
        document.querySelector('meta[name="theme-color"]')?.setAttribute('content', themeColors[lookChoice][theme]);
    }

    applyTheme();
    // With Device, the open app follows the device, for example to dark mode at sunset.
    darkDevice?.addEventListener('change', () => {
        if (!themeChoice) {
            applyTheme();
        }
    });

    // Where the main places are (css/navigation.css, docs/features/main-navigation.md): data-nav="bottom" on <html> for the
    // bottom bar, the default. The Settings page can pick the top bar, and a wide window always has it.
    // tests/js/app-navigation.test.mjs tests this and the two parts below.
    const navigationKey = 'rsipe.navigation';
    // The query of css/wide-layout.css.
    const wideWindow = typeof window.matchMedia === 'function'
        ? window.matchMedia('screen and (min-width: 840px) and (min-height: 480px)')
        : null;
    let navigationChoice = validNavigation(readStorage(navigationKey));

    function validNavigation(value) {
        return value === 'top' ? 'top' : 'bottom';
    }

    function applyNavigation() {
        const data = document.documentElement.dataset;
        if (navigationChoice === 'bottom' && !wideWindow?.matches) {
            data.nav = 'bottom';
        } else {
            delete data.nav;
        }
    }

    applyNavigation();
    wideWindow?.addEventListener('change', applyNavigation);
    // A device kept as signed in (Services/AccountStore.cs): the static shell of index.html then leaves out its top
    // bar with the bottom bar, as the app does a moment later.
    if (readStorage('rsipe.account')?.startsWith('in\n')) {
        document.documentElement.dataset.member = '';
    }

    // Back (docs/features/back-and-quitting.md). Each entry keeps rsipeDepth: how many entries it is above the start
    // screen. The tabs and the top bar's buttons go that many back and then push their page, so Back from any page ends
    // on the start screen. In the installed app a tap on the start screen also lays a "guard" entry on it, so the first
    // Back there is heard by the app, which asks before the second one leaves.
    const quitKey = 'rsipe.quit';
    // Firefox for Android under 164 shows an empty window on Back from the first entry (Mozilla bug 2079243).
    const firefoxBackFix = 164;
    const moveMs = 1000;
    // The move of this script that is on its way: its popstate ends it.
    let moving = null;

    function basePath() {
        return new URL(document.baseURI).pathname;
    }

    function isHome(url) {
        return new URL(url ?? window.location.href, window.location.href).pathname === basePath();
    }

    // Undefined for an entry with no start screen under it: the page a window started on, until the first tap.
    function depthOf(state, url) {
        return state?.rsipeDepth ?? (isHome(url) ? 0 : undefined);
    }

    function oldFirefox() {
        const version = /Android.*Firefox\/(\d+)/.exec(navigator.userAgent ?? '');
        return version !== null && Number(version[1]) < firefoxBackFix;
    }

    // Whether the app hears a Back on the start screen, instead of closing at once: only the installed app on Android (on
    // a PC, Back does not close a window), and there also with the question off in a Firefox that can't close it.
    function quitHeld() {
        const installed = window.matchMedia?.('(display-mode: standalone), (display-mode: minimal-ui)').matches === true;
        return installed && /Android/.test(navigator.userAgent ?? '') && (oldFirefox() || readStorage(quitKey) !== 'off');
    }

    // Makes the current start screen entry the "base" and pushes the guard on it. ShortMessageBar.razor reads the
    // base's userState to say its message. The scroll mode is per entry and a push copies it: 'manual' on the base
    // keeps the start screen's scroll when Back lands there. rsipeGuardAbove marks a base this version laid, so a
    // base from before it (no guard above it) is told from one the step forward may leave.
    function layGuard(state) {
        const { rsipePrevious, ...entry } = state;
        window.history.scrollRestoration = 'manual';
        replaceState.call(window.history, { ...state, rsipeDepth: 0, rsipeQuit: 'base', rsipeGuardAbove: true, userState: oldFirefox() ? 'quit-swipe' : 'quit-ask' }, '');
        pushState.call(window.history, { ...entry, rsipeDepth: 0, rsipeQuit: 'guard', userState: null }, '');
        window.history.scrollRestoration = 'auto';
    }

    // At each tap, before anything reacts to it: a browser keeps an entry for Back only when a tap made it. It lays
    // the start screen under a page that has none, and the guard on the start screen.
    function prepareBack() {
        const state = window.history.state ?? { _index: 0, userState: null };
        const url = window.location.href;
        if (!isHome(url) && !(state.rsipeDepth > 0)) {
            const home = new URL(basePath(), url).href;
            // One lower than the page in Blazor's count, so the move there is 'back' (turnPage).
            replaceState.call(window.history, { _index: (state._index ?? 0) - 1, userState: null, rsipeDepth: 0 }, '', home);
            if (quitHeld()) {
                layGuard(window.history.state);
            }
            const page = { ...state, _index: state._index ?? 0, userState: state.userState ?? null, rsipeDepth: 1, rsipePrevious: home };
            pushState.call(window.history, withEditor(page, url, true), '', url);
        } else if (depthOf(state, url) === 0 && state.rsipeQuit !== 'guard' && quitHeld()) {
            layGuard(state);
        }
    }

    // history.go(delta), settled by its popstate: true then, false (with a warning) when none comes within moveMs. With
    // hidden, Blazor does not hear the move, so it draws nothing for it. With goesOn, the caller moves on from the entry
    // it lands on, so landed() leaves that entry alone.
    function move(delta, { hidden = false, goesOn = hidden } = {}) {
        return new Promise(resolve => {
            const timer = setTimeout(() => {
                console.warn(`history.go(${delta}) made no move within 1 s.`);
                moving = null;
                resolve(false);
            }, moveMs);
            moving = {
                hidden,
                goesOn,
                end() {
                    clearTimeout(timer);
                    resolve(true);
                },
            };
            window.history.go(delta);
        });
    }

    function landed() {
        const quit = window.history.state?.rsipeQuit;
        if (quit === 'guard' && !quitHeld()) {
            // Turned off since the guard was made: one step further, unseen, so the next Back leaves the app.
            move(-1, { hidden: true });
        } else if (quit === 'base' && oldFirefox()) {
            // That Firefox hears every Back, also without a new tap: the app stays. After Blazor read this entry.
            setTimeout(() => layGuard(window.history.state));
        }
    }

    // A base made before the question was turned off becomes a plain start screen on any move to it, before Blazor
    // reads it, so nothing asks. Its scroll mode goes back to 'auto' once the browser has handled this move: pushes
    // from it copy the mode.
    function clearBase() {
        if (window.history.state?.rsipeQuit === 'base' && !quitHeld()) {
            const { rsipeQuit, rsipeGuardAbove, ...entry } = window.history.state;
            replaceState.call(window.history, { ...entry, userState: null }, '');
            setTimeout(() => { window.history.scrollRestoration = 'auto'; });
        }
    }

    // Before the other popstate listeners and Blazor's own: this script runs first.
    window.addEventListener('popstate', event => {
        const done = moving;
        if (done) {
            moving = null;
            if (done.hidden) {
                event.stopImmediatePropagation();
            }
            done.end();
        } else if (window.history.state?.rsipeQuit === 'base' && window.history.state.rsipeGuardAbove === true && quitHeld() && shownPath !== basePath()) {
            // Firefox for Android skips on Back an entry that got no tap while it was shown, such as a guard laid by
            // the tap that opened a page. Go to the guard before Blazor hears the move, so no message shows and the
            // scroll place stays. shownPath still holds the page left, as turnPage runs after this. Only a base this
            // version laid carries rsipeGuardAbove: a base from before it can have no guard above it (a script's push
            // laid none), and stepping forward would land on the page again, Back after Back. It keeps the old
            // behaviour: the message, then the next Back closes.
            event.stopImmediatePropagation();
            move(1);
            return;
        }
        clearBase();
        if (!done?.goesOn) {
            landed();
        }
    });

    // The side a new page comes from (css/motion.css): data-way on <html> is 'forward', 'back', or 'switch' after a tap
    // in the bottom bar. It is set at each change of path, before Blazor draws the new page. A Back of the phone is
    // told by Blazor's own count of the entry in its history state (_index).
    let shownPath = window.location.pathname;
    let shownIndex = window.history.state?._index ?? 0;
    let tapped = null;

    function turnPage(way) {
        const path = window.location.pathname;
        const index = window.history.state?._index ?? 0;
        if (path !== shownPath) {
            document.documentElement.dataset.way = tapped ?? way(index);
            shownPath = path;
        }
        tapped = null;
        shownIndex = index;
    }

    // Before Blazor's own popstate handler: this script runs first.
    window.addEventListener('popstate', () => turnPage(index => (index < shownIndex ? 'back' : 'forward')));

    // The recipe page's bar shows the recipe's name once the large title is under it (Components/RecipeTopRow.razor).
    window.addEventListener('scroll', () => {
        const barTitle = document.querySelector('.bar-title');
        const heading = barTitle && document.querySelector('.app-main h1');
        if (heading) {
            barTitle.classList.toggle('bar-title-on',
                heading.getBoundingClientRect().bottom <= barTitle.parentElement.getBoundingClientRect().bottom);
        }
    }, { passive: true });

    // Calls a [JSInvokable] method of .NET. A failure shows in the console with the method's name,
    // instead of as an unhandled rejection.
    function callDotNet(listener, method, ...args) {
        listener.invokeMethodAsync(method, ...args).catch(error => console.error(`RSipe: ${method} failed.`, error));
    }

    // Opens the share sheet with this data. Closing it without a pick throws AbortError: that is no failure.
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

    // Error reports (docs/features/client-errors.md): each uncaught error, unhandled rejected promise and
    // unhandled .NET error goes to the API once per start, at most 10 per start. The API logs it, so
    // it reaches the server's logs. Nothing runs for it until an error happens.
    const maxReports = 10;
    const versionTimeoutMs = 1000;
    // The API's limits (ClientErrorEndpoints.cs): longer text is cut here, so a report of mostly ASCII text
    // stays under the API's 16 KB. The cuts count characters, so a report full of other text can still
    // be refused with 413.
    const maxMessageLength = 1000;
    const maxStackLength = 8000;
    const maxPathLength = 300;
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
    // Also a start where .NET fails to load: Blazor 10 leaves "Failed to start platform" unhandled.
    window.addEventListener('unhandledrejection', event => reportThrown('rejection', event.reason));

    // No browser menu on a link, a picture or a control: a long press or a right-click opens the browser's
    // menu (on a link, "Open in new tab"), which CSS cannot stop. app.css marks the controls with
    // --press-control, which inherits, so this also covers the text and icons inside one. A link or a
    // picture is found from the element pressed, so the text inside a link is covered too. Other text
    // keeps the menu, and with a mouse the text of a link stays selectable: only its menu goes.
    document.addEventListener('contextmenu', event => {
        const target = event.target;
        if (target instanceof Element
            && (target.closest('a[href], img') || window.getComputedStyle(target).getPropertyValue('--press-control'))) {
            event.preventDefault();
        }
    });

    // Escape in a field with suggestions closes its list, not the sheet around it (Components/Sheet.razor). The capture
    // phase runs before the field's own handler, so the field still says that its list is open.
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && event.target?.matches?.('[role="combobox"][aria-expanded="true"]')) {
            event.preventDefault();
        }
    }, true);

    // The on-screen keyboard covers the bottom of the page and does not make it shorter: an open sheet stands above it
    // (--keyboard and --visible, css/share-dialog-and-recipe-list.css .sheet), and the field typed in scrolls into view.
    const viewport = window.visualViewport;
    function followKeyboard(resized) {
        const style = document.documentElement.style;
        // A pinched page is shorter too, and has no keyboard.
        if (viewport.scale > 1.01 || window.innerHeight - viewport.height <= 1) {
            style.removeProperty('--keyboard');
            style.removeProperty('--visible');
            return;
        }

        style.setProperty('--keyboard', `${Math.max(0, Math.round(window.innerHeight - viewport.height - viewport.offsetTop))}px`);
        style.setProperty('--visible', `${Math.round(viewport.height)}px`);
        if (resized) {
            reveal(document.activeElement);
        }
    }
    viewport?.addEventListener('resize', () => followKeyboard(true));
    viewport?.addEventListener('scroll', () => followKeyboard(false));

    // A field with suggestions goes to the top of the sheet's body, its label first, so its list shows under it,
    // above the keyboard. Only the body scrolls: scrollIntoView would also move the sheet's title off the screen.
    function reveal(field) {
        const body = field?.closest?.('.sheet-body');
        if (!body) {
            return;
        }

        if (field.matches('[role="combobox"]')) {
            body.scrollTop += (field.labels[0] ?? field).getBoundingClientRect().top - body.getBoundingClientRect().top;
        } else {
            field.scrollIntoView({ block: 'nearest' });
        }
    }
    // A frame later: the list is on the page only then.
    document.addEventListener('input', event => {
        if (event.target?.matches?.('[role="combobox"]')) {
            window.requestAnimationFrame(() => reveal(event.target));
        }
    });

    // The history trail: each entry this page pushes keeps the address of the entry before it in its state
    // (rsipePrevious, next to Blazor's own fields), so a back button can tell when the entry before is its own
    // target and go back to it, instead of pushing the address again (Services/NavigationHistory.cs,
    // docs/features/history-after-a-save.md). The state survives a reload. The first entry of a window, and one this script did not make, has none.
    function currentAddress() {
        return window.location.href.split('#')[0];
    }

    function withPrevious(state, previous) {
        return state !== null && typeof state === 'object' && previous !== null ? { ...state, rsipePrevious: previous } : state;
    }

    // The editor's own entries: an entry at an editor address (a new recipe, or a recipe's edit pages) also keeps
    // rsipeEditor = { depth, before }. depth counts the entries of this editor visit up to and including this one
    // (the first one is 1), and before is the address of the entry before the first one, or null when it is not
    // known. After a save, .NET goes back `depth` entries to leave the editor's pages out of the history
    // (Services/NavigationHistory.cs). An entry made by a push from a page that is not an editor address starts at
    // 1. The first entry of a window has no state, so it counts as 1 for the push after it.
    const editorAddress = /\/recipes\/(new|-?\d+\/edit)(\/|$)/;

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
        // A replace keeps the entry's place in the editor's visit.
        return { ...state, rsipeEditor: known ?? { depth: 1, before } };
    }

    // rsipeDepth of a pushed or replaced entry (the Back section above). A replace keeps the entry's place, and on
    // the start screen what a Back there needs of it.
    function withDepth(state, url, pushing) {
        if (state === null || typeof state !== 'object') {
            return state;
        }

        const depth = depthOf(window.history.state, window.location.href);
        if (pushing) {
            return depth === undefined ? state : { ...state, rsipeDepth: depth + 1 };
        }

        const kept = depth ?? (isHome(url) ? 0 : undefined);
        const quit = isHome(url) ? window.history.state?.rsipeQuit : undefined;
        return {
            ...state,
            ...(kept !== undefined && { rsipeDepth: kept }),
            ...(quit && { rsipeQuit: quit }),
            ...(quit === 'base' && { userState: window.history.state.userState }),
            ...(quit === 'base' && window.history.state.rsipeGuardAbove === true && { rsipeGuardAbove: true }),
        };
    }

    const pushState = window.history.pushState;
    const replaceState = window.history.replaceState;
    window.history.pushState = function (state, unused, url) {
        // A script can push a page from the base without a tap: lay the guard first, so Back from that page ends on
        // the start screen (in Chrome on the guard, in Firefox via the step forward to it). Without it Back lands on
        // the base and the step forward would go onto the page again.
        if (window.history.state?.rsipeQuit === 'base' && quitHeld() && !isHome(url)) {
            layGuard(window.history.state);
        }
        pushState.call(window.history, withDepth(withEditor(withPrevious(state, currentAddress()), url, true), url, true), unused, url);
        turnPage(() => 'forward');
    };
    // The entry before does not change, so a replace keeps what this entry knows of it.
    window.history.replaceState = function (state, unused, url) {
        replaceState.call(window.history, withDepth(withEditor(withPrevious(state, window.history.state?.rsipePrevious ?? null), url, false), url, false), unused, url);
        turnPage(() => 'forward');
    };

    // The keyboard focus. Docs: docs/features/focus-and-long-press.md.
    const shows = element => element.getClientRects().length > 0;
    const hasNoFocus = () => !document.activeElement || document.activeElement === document.body;

    // A heading is not focusable by itself.
    function focusHeadingOrControl(element, options) {
        if (element.matches('h1, h2, h3') && !element.hasAttribute('tabindex')) {
            element.tabIndex = -1;
        }
        element.focus(options);
    }

    // The page's title takes the focus, also one drawn later or a second one after a loading title. It takes it only
    // from what had it when the page opened, or when nothing has it, and it stops at the first key or tap.
    const inputEvents = ['keydown', 'pointerdown', 'click'];
    let titleObserver = null;

    function stopTitleFocus() {
        titleObserver?.disconnect();
        titleObserver = null;
        inputEvents.forEach(type => window.removeEventListener(type, stopTitleFocus, true));
    }

    function focusPageTitle() {
        stopTitleFocus();
        let from = document.activeElement;
        const look = () => {
            if (!hasNoFocus() && document.activeElement !== from)
                return;

            const title = [...document.querySelectorAll('h1')].find(shows);
            if (title && title !== document.activeElement) {
                focusHeadingOrControl(title, { preventScroll: true });
                from = title;
            }
        };
        titleObserver = new MutationObserver(look);
        titleObserver.observe(document.body, { childList: true, subtree: true, attributeFilter: ['hidden'] });
        inputEvents.forEach(type => window.addEventListener(type, stopTitleFocus, true));
        look();
    }

    // A control that takes itself off the page would drop the focus. With data-focus-next="selector, …" on it, what
    // matches takes the focus instead: of the first selector that shows anything, the one in the control's old place,
    // else the last one. It waits until one shows, and stops when the focus or a tap goes elsewhere.
    let followed = null;

    function stopFollowing() {
        followed?.observer.disconnect();
        followed = null;
    }

    function follow(target) {
        const control = target?.closest?.('[data-focus-next]') ?? null;
        stopFollowing();
        const wanted = control?.dataset?.focusNext;
        if (!wanted)
            return;

        const selectors = wanted.split(',').map(selector => selector.trim());
        const place = [...document.querySelectorAll(selectors[0])].indexOf(control);
        const observer = new MutationObserver(moveOn);
        followed = { control, selectors, place, observer };
        observer.observe(document.body, { childList: true, subtree: true, attributeFilter: ['hidden'] });
    }

    function moveOn() {
        if (!followed)
            return;

        const { control, selectors, place } = followed;
        if (control.isConnected && shows(control))
            return;

        if (!hasNoFocus() && document.activeElement !== control) {
            stopFollowing();
            return;
        }

        for (const selector of selectors) {
            const matches = [...document.querySelectorAll(selector)].filter(shows);
            if (matches.length > 0) {
                stopFollowing();
                const next = matches[place] ?? matches[matches.length - 1];
                // To the page's title, the focus goes as on a new page: a loading title can give way to the page's own.
                if (next.matches('h1')) {
                    focusPageTitle();
                } else {
                    focusHeadingOrControl(next);
                }
                return;
            }
        }
    }

    // A control that is off while its call runs has aria-disabled="true", not `disabled`: a disabled control drops the
    // keyboard focus to the page. So a tap, Enter or Space on it must do nothing: this stops the click before
    // Blazor's handlers, and before a form submits (Enter in a field clicks the form's first submit button).
    // A prevented click on a tick box leaves it as it was, with no change event (standard browser behaviour);
    // a click on its label reaches the box as a click and is stopped here too.
    window.addEventListener('click', event => {
        if (event.target instanceof Element && event.target.closest('button[aria-disabled="true"], input[aria-disabled="true"]')) {
            event.preventDefault();
            event.stopPropagation();
        }
    }, true);

    // What a tap says about the way of the next page (turnPage), ahead of the history: the Back button and the title
    // can push an address instead of going back, and the bottom bar's places are side by side.
    window.addEventListener('click', event => {
        const link = event.target?.closest?.('a[href]');
        if (link?.matches('.tab')) {
            tapped = 'switch';
        } else {
            tapped = link?.matches('.back-link, .app-title') ? 'back' : null;
        }
    }, true);

    // The start screen under the page, and the quit guard (the Back section above). A click a script makes is no tap.
    window.addEventListener('click', event => {
        if (event.isTrusted !== false) {
            prepareBack();
        }
    }, true);

    // A change cannot be cancelled, so a pick on a select that is off while its call runs is undone here: the value
    // goes back to the option Blazor marked selected, and the event is stopped, so Blazor never sees the pick.
    // This also undoes a pick made from a phone's picker while the call ran.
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

    // A tap on the "Ready in" bar moves the nearest handle (docs/features/search.md). Only the handles take pointer
    // events, so a tap between them lands on the bar. A press that started on a handle is a drag, not a tap. The
    // handle moves through its own input event, as a drag does.
    let pressed = null;
    window.addEventListener('pointerdown', event => { pressed = event.target; }, true);
    window.addEventListener('click', event => {
        if (!event.target?.matches?.('.range, .range-track, .range-fill') || pressed?.matches?.('.range-input')) {
            return;
        }

        const bar = event.target.closest('.range');
        const [low, high] = bar.querySelectorAll('.range-input');
        const { left, width } = bar.getBoundingClientRect();
        // A handle's centre stops half a handle (22px) inside each end.
        const at = Math.min(Math.max(Math.round((event.clientX - left - 22) / (width - 44) * low.max), 0), Number(low.max));
        const toLow = Math.abs(at - low.value);
        const toHigh = Math.abs(at - high.value);
        // Handles at the same distance, also two on one step: a tap on the left takes the shortest time's.
        const handle = toLow < toHigh || (toLow === toHigh && at < Number(low.value)) ? low : high;
        if (at !== Number(handle.value)) {
            handle.value = String(at);
            handle.dispatchEvent(new Event('input', { bubbles: true }));
        }
    });

    // For data-focus-next (follow, above).
    window.addEventListener('focusin', event => follow(event.target));
    // Not every browser focuses a button on a tap.
    window.addEventListener('click', event => follow(event.target), true);
    window.addEventListener('pointerdown', event => {
        if (followed && !followed.control.contains(event.target)) {
            stopFollowing();
        }
    }, true);

    // A reload keeps an open popup menu's history entry, but the menu is closed again and Blazor starts with no
    // history state, so no menu owns the entry and the first Back would do nothing. At the start this script
    // takes that entry off with a Back, before .NET starts. A move to the entry before is no page load.
    // The state is PopupHistory.State (Components/PopupHistory.cs), kept in Blazor's userState.
    if (window.history.state?.userState === 'popup-menu') {
        window.history.back();
    }

    // The install offer (Layout/InstallBanner.razor): only on Android, in a browser tab, until it is closed
    // on this device. Chrome sends beforeinstallprompt early, so it is kept from here, not from the banner.
    const installClosedKey = 'rsipe.install-closed';
    let installEvent = null;
    let installListener = null;
    // Also kept in memory: when the browser blocks storage, Close still works until the page reloads.
    let installClosed = false;

    function closeInstallOffer() {
        installClosed = true;
        writeStorage(installClosedKey, '1');
    }

    // '' for no offer, 'prompt' when a tap on Install can open the browser's own dialog, else 'menu'.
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

    // Full screen (Components/FullScreenButton.razor): the one way a page can hide the browser's address bar.
    let fullScreenListener = null;

    function leaveFullScreen() {
        if (document.fullscreenElement) {
            document.exitFullscreen().catch(error => console.warn('RSipe could not leave full screen.', error));
        }
    }

    // A device with the freezer reminder, the invitation notices or the join request notices on sends its subscription to
    // the server again, some seconds after the start, so one that got lost comes back. Without any, nothing loads
    // (js/push.js, docs/features/freezer-reminders.md).
    if (readStorage('rsipe.reminder') || readStorage('rsipe.invites') || readStorage('rsipe.requests')) { // secret-ok: the names of localStorage entries
        setTimeout(() => import('./push.js')
            .then(push => push.refresh())
            .catch(error => console.warn('RSipe could not renew the push settings.', error)), reminderRenewDelayMs);
    }

    // Every notification of the app, at the end of a session. Without a registered service worker there are none, and
    // nothing is waited for: a sign-out never hangs on it.
    function closeNotifications() {
        navigator.serviceWorker?.getRegistration()
            .then(registration => registration?.getNotifications())
            .then(notifications => notifications?.forEach(notification => notification.close()))
            .catch(error => console.warn('RSipe could not close its notifications.', error));
    }

    // A Date as yyyy-MM-dd on the device's clock.
    function dayText(date) {
        const pad = number => String(number).padStart(2, '0');
        return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
    }

    // The API calls on their way, by their number, so that .NET can stop one.
    const apiCalls = new Map();

    window.rsipe = {
        // The API calls of .NET (Services/BrowserFetch.cs), which also decides when to stop one: at its time limit, or
        // when the caller cancels it.
        api: {
            // The reply: the status, the Content-Type, the Retry-After, the X-RSipe-Corrected header and the body, each
            // on a line of its own; the body is the rest (Services/ApiAnswer.cs).
            async send(call, method, path, body) {
                const stopper = new AbortController();
                apiCalls.set(call, stopper);
                try {
                    const response = await fetch(path, {
                        method,
                        body,
                        headers: body === null ? {} : { 'Content-Type': 'application/json; charset=utf-8' },
                        signal: stopper.signal,
                    });
                    const header = name => response.headers.get(name) ?? '';
                    return [response.status, header('Content-Type'), header('Retry-After'), header('X-RSipe-Corrected'), await response.text()].join('\n');
                } finally {
                    apiCalls.delete(call);
                }
            },
            stop(call) {
                apiCalls.get(call)?.abort();
            },
        },

        // The language picked above, for the .NET culture (AppCulture.cs).
        language() {
            return document.documentElement.lang;
        },

        // For the Settings page (Pages/SettingsPage.razor, through Services/BrowserLanguage.cs).
        languageChoice: {
            // 'system' for Device, 'nl' or 'en'.
            choice() {
                return languageChoice ?? 'system';
            },
            // What Device gives: 'nl' or 'en'.
            device: deviceLanguage,
            // Keeps the pick on this device; it applies at the next start. Returns false when it could
            // not keep it (no localStorage): the choice then stays as it was.
            choose(choice) {
                const picked = validLanguage(choice);
                const kept = picked ? writeStorage(languageKey, picked) : removeStorage(languageKey);
                if (kept) {
                    languageChoice = picked;
                }
                return kept;
            },
        },

        closeNotifications,

        // Called by .NET once, at the first render: the tools that measure a start read it here.
        markStart(milliseconds) {
            document.documentElement.dataset.startTime = String(Math.round(milliseconds));
        },

        // The first match that shows: a selector can list the same place of both navigations (css/navigation.css).
        focus(selector) {
            const matches = [...document.querySelectorAll(selector)];
            (matches.find(match => match.getClientRects().length > 0) ?? matches[0])?.focus();
        },

        // For a control that takes the place of the one that had the focus: moves it only when nothing has it, so a user
        // who went on to another field stays there, and without a scroll.
        focusIfLost(selector) {
            if (document.activeElement === document.body) {
                document.querySelector(selector)?.focus({ preventScroll: true });
            }
        },

        // For Services/PageFocus.cs.
        pageFocus: {
            open: focusPageTitle,

            // For a page that drops its content, such as on an ended session: only when nothing has the focus.
            openIfLost() {
                if (hasNoFocus()) {
                    focusPageTitle();
                }
            },

            // After a refused save: the first field that is marked wrong, or else the first error message, takes the focus.
            // With `within`, only the fields of that form: a page can have more than one open.
            firstInvalid(within) {
                const form = within ? document.querySelector(within) : document;
                const wrong = [...form?.querySelectorAll('[aria-invalid="true"]:not([type="file"]), .field-error') ?? []].find(shows);
                if (!wrong)
                    return;

                if (wrong.matches('.field-error')) {
                    wrong.tabIndex = -1;
                }
                // A field that has the focus already, after Enter in it: leaving it first has it read out again.
                if (document.activeElement === wrong) {
                    wrong.blur();
                }
                wrong.focus();
            },
        },

        // For Components/OfflineGate.razor, which hides its content while offline: the focus is never lost unseen.
        gate: {
            kept: null,
            hid(reason) {
                // A modal dialog in a hidden part would still block the rest of the page.
                document.querySelectorAll('.offline-gate[hidden] dialog[open]').forEach(dialog => {
                    // A sheet holds what was typed: shown() opens it again.
                    if (dialog.classList?.contains('sheet')) {
                        dialog.dataset.gated = '';
                    }
                    dialog.close();
                });
                // In a part that is closed itself, such as another tab's panel, nothing the user saw was hidden.
                if (reason.closest('[hidden]'))
                    return;

                const active = document.activeElement;
                if (active === document.body || active?.closest('[hidden]')) {
                    this.kept = active;
                    reason.focus({ preventScroll: true });
                }
            },
            // The reason is gone, and with it the focus: it goes back to where it was, else to the page's title.
            shown() {
                document.querySelectorAll('dialog[data-gated]').forEach(dialog => {
                    // In a part inside another one it can still be hidden: that part's gate calls again.
                    if (!dialog.closest('[hidden]')) {
                        delete dialog.dataset.gated;
                        // As when it first opened: no keyboard by itself.
                        window.rsipe.dialog.sheet(dialog.id);
                    }
                });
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

        // For Services/NavigationHistory.cs: the address of the history entry before this one without its
        // #fragment, or null when this entry is the first one of the window or was not made by this script.
        history: {
            previous() {
                return window.history.state?.rsipePrevious ?? null;
            },

            // For Services/NavigationHistory.cs: goes back to the start screen, or returns false when no entry is
            // above it, so the caller shows it itself.
            toHome() {
                if (moving) {
                    return true;
                }
                const depth = depthOf(window.history.state, window.location.href);
                if (!(depth > 0)) {
                    return false;
                }
                move(-depth);
                return true;
            },

            // The same without Blazor hearing it, before a push to one of the main places. False while another move is
            // on its way (a second tap): the caller then does nothing.
            async leaveForPlace() {
                if (moving) {
                    return false;
                }
                const depth = depthOf(window.history.state, window.location.href);
                if (depth > 0) {
                    await move(-depth, { hidden: true });
                }
                return true;
            },

            // For Services/NavigationHistory.cs (leaving the editor): how many entries this editor visit has up to and including
            // this one, or 0 when this entry is not an editor entry this script made; and the address of the entry before the
            // visit (without its #fragment), or null when that is not known.
            editorDepth() {
                return window.history.state?.rsipeEditor?.depth ?? 0;
            },

            editorBefore() {
                return window.history.state?.rsipeEditor?.before ?? null;
            },

            // The same as history.go(delta), settled once the browser has made the move (Blazor's own popstate handler has
            // run then, so the page has started to show the entry). Resolves true when the move came, and false (with a
            // warning) after a second when none came.
            goAndWait(delta) {
                return new Promise(resolve => {
                    // Added at the call, so it runs after Blazor's listener.
                    const onMove = () => {
                        window.removeEventListener('popstate', onMove);
                        resolve(true);
                    };
                    window.addEventListener('popstate', onMove);
                    move(delta, { goesOn: true }).then(moved => {
                        if (!moved) {
                            window.removeEventListener('popstate', onMove);
                            resolve(false);
                        }
                    });
                });
            },

            // For Services/BrowserHistory.cs: the state this entry was pushed with (Blazor's userState, a string), or
            // null. Blazor reads it only on a move, so after a reload this is the only way to know it.
            entryState() {
                const state = window.history.state?.userState;
                return typeof state === 'string' ? state : null;
            },
        },

        // True when the cook pinched the page larger: cooking mode then takes no swipe (Services/BrowserZoom.cs).
        zoomedIn() {
            return (window.visualViewport?.scale ?? 1) > 1.01;
        },

        // The device's day as yyyy-MM-dd (Services/BrowserToday.cs).
        today() {
            return dayText(new Date());
        },

        // The device's day at a moment, given in milliseconds since 1970. It takes that moment's
        // own offset, so summer and winter time are right (Services/BrowserToday.cs).
        localDay(milliseconds) {
            return dayText(new Date(milliseconds));
        },

        // The minutes after midnight on the device's clock at that moment (Services/BrowserToday.cs).
        localMinutes(milliseconds) {
            const moment = new Date(milliseconds);
            return moment.getHours() * 60 + moment.getMinutes();
        },

        // For the Settings page (Pages/SettingsPage.razor, through Services/BrowserTheme.cs).
        theme: {
            // 'system' for Device, 'light' or 'dark'.
            choice() {
                return themeChoice ?? 'system';
            },
            // What Device gives now: 'light' or 'dark'.
            device: deviceTheme,
            // Applies the pick at once and keeps it on this device. Without localStorage it lasts
            // until the app closes.
            choose(choice) {
                themeChoice = validTheme(choice);
                applyTheme();
                if (themeChoice) {
                    writeStorage(themeKey, themeChoice);
                } else {
                    removeStorage(themeKey);
                }
            },
            // The style picks work the same way: applied at once, kept on this device.
            // 'calm' or 'ink'.
            look() {
                return lookChoice;
            },
            chooseLook(look) {
                lookChoice = validLook(look);
                applyTheme();
                writeStorage(lookKey, lookChoice);
            },
            // The accent the look shows now.
            accent: shownAccent,
            chooseAccent(accent) {
                accentChoice = accent;
                applyTheme();
                writeStorage(accentKey, accent);
            },
            // 'bottom' or 'top': the pick, also in a wide window, which always has the top bar.
            navigation() {
                return navigationChoice;
            },
            chooseNavigation(navigation) {
                navigationChoice = validNavigation(navigation);
                applyNavigation();
                writeStorage(navigationKey, navigationChoice);
            },
            // 'normal', 'large' or 'larger'.
            textSize() {
                return textSizeChoice;
            },
            chooseTextSize(size) {
                textSizeChoice = validTextSize(size);
                applyTheme();
                writeStorage(textSizeKey, textSizeChoice);
            },
        },

        // For the recipe page (Services/BrowserPrint.cs). docs/features/printing.md.
        print: {
            // The tab's title, which "Save as PDF" in the print dialog takes as the file's name. No title
            // (null) puts back the one index.html had when this script ran.
            setTitle(title) {
                document.title = title || appTitle;
            },
            // Opens the print dialog. Resolves to false when it is sure that no print started: in an
            // iPhone or iPad Home Screen app (the only place with navigator.standalone), iOS 27 ignores
            // window.print() without an error or a beforeprint event (WebKit bug 327504), so no event
            // within a second means it failed. Everywhere else it resolves to true at once.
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

        // The app's modal dialogs: Services/BrowserDialog.cs. Sharing and copying
        // text (the share panel and the shopping list): Services/BrowserShare.cs. docs/features/share-links.md.
        dialog: {
            // Closing puts the focus back on the button that opened the dialog.
            close(id) {
                document.getElementById(id)?.close();
            },
            // Opens a sheet (Components/Sheet.razor) as a modal: the browser makes the page behind it inert, keeps Tab
            // inside and closes it on Escape. The dialog takes the focus, so a phone shows no keyboard yet. With a
            // mouse the field marked data-sheet-focus takes it, and a button marked autofocus keeps it.
            sheet(id) {
                const dialog = document.getElementById(id);
                if (!dialog || dialog.open)
                    return;

                dialog.showModal();
                if (dialog.querySelector('[autofocus]'))
                    return;

                const field = window.matchMedia?.('(pointer: coarse)').matches ? null : dialog.querySelector('[data-sheet-focus]');
                (field ?? dialog).focus();
            },
            // True for a sheet that the offline gate closed and will open again.
            gated(id) {
                return document.getElementById(id)?.dataset.gated !== undefined;
            },
        },

        share: {
            canShare() {
                return typeof navigator.share === 'function';
            },
            // The phone's share sheet, for a link.
            send(title, url) {
                return openShareSheet({ title, url });
            },
            // The phone's share sheet, for text: the shopping list.
            sendText(title, text) {
                return openShareSheet({ title, text });
            },
            // Copies to the clipboard. When the browser refuses, the field is selected for a copy by hand.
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
            // The clipboard's text, or null when the browser refuses to read it.
            async paste() {
                try {
                    return await navigator.clipboard.readText();
                } catch (error) {
                    console.warn('RSipe could not read the clipboard.', error);
                    return null;
                }
            },
            // Selects the text of a field, for a field that shows only after a copy was refused.
            select(id) {
                document.getElementById(id)?.select();
            },
        },

        visibility: {
            // Whether the page is hidden now (another tab, a locked screen), for the cards of the imports, which ask only while it shows.
            hidden() {
                return document.visibilityState === 'hidden';
            },

            // Called by .NET once: the app checks the API again each time it comes back to the foreground.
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

        // Whether the window is wide (Services/WideScreen.cs), for the recipe lists, recipe page, type picker and admin
        // Ingredients page, whose markup changes with the width. The query is the one of css/wide-layout.css.
        wide: {
            // Called by .NET once. Returns whether the window is wide now; .NET gets OnChanged(wide) each time that changes.
            subscribe(listener) {
                if (!wideWindow) {
                    return false;
                }
                wideWindow.addEventListener('change', () => callDotNet(listener, 'OnChanged', wideWindow.matches));
                return wideWindow.matches;
            },
        },

        // The Full screen button of cooking mode. Started by a tap, left by a second tap, Back or Esc.
        fullscreen: {
            // Called by .NET each time cooking mode opens (Components/FullScreenButton.razor); release undoes it.
            // Returns false (no button) when the browser has no Fullscreen API, or the
            // window is full screen already another way (F11, or an app that opens in full screen).
            // Else .NET gets OnFullScreenChange(active) whenever full screen starts or ends.
            subscribe(listener) {
                if (!document.fullscreenEnabled
                    || (window.matchMedia?.('(display-mode: fullscreen)').matches && !document.fullscreenElement)) {
                    return false;
                }
                fullScreenListener = () => callDotNet(listener, 'OnFullScreenChange', Boolean(document.fullscreenElement));
                document.addEventListener('fullscreenchange', fullScreenListener);
                return true;
            },
            // Called by a tap: the browser needs that gesture.
            toggle() {
                if (document.fullscreenElement) {
                    leaveFullScreen();
                } else {
                    document.documentElement.requestFullscreen()
                        .catch(error => console.warn('RSipe could not start full screen.', error));
                }
            },
            // Called by .NET when the page closes: full screen ends with cooking mode.
            release() {
                if (fullScreenListener) {
                    document.removeEventListener('fullscreenchange', fullScreenListener);
                    fullScreenListener = null;
                }
                leaveFullScreen();
            },
        },

        install: {
            // Called by .NET once, after the first render. Returns the offer now; .NET gets OnInstallOffer(offer) when it changes.
            subscribe(listener) {
                installListener = listener;
                return installOffer();
            },
            // Opens the browser's install dialog (offer 'prompt'). The event works once: when the member
            // does not accept, the offer falls back to the menu text; when they accept, the banner goes.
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
            // Close on the banner: it stays away on this device.
            close() {
                closeInstallOffer();
                tellInstallOffer();
            },
        },

        errors: {
            // Called by .NET for each unhandled .NET error and each handled failure (Services/ClientErrorLogger.cs).
            report(kind, message, stack) {
                reportError(kind, message, stack);
            },
        },
    };

    // The error bar is fixed at the bottom of the window: its height, 0 while it is hidden, is room under the page, so it
    // covers no control that has the focus (css/editor-fields-and-notices.css). This script runs before the bar exists.
    document.addEventListener('DOMContentLoaded', () => {
        const bar = document.getElementById('blazor-error-ui');
        new ResizeObserver(() => {
            document.documentElement.style.setProperty('--error-bar', `${bar.offsetHeight}px`);
            // The bar most often shows after a press, on a control that has the focus already: room alone scrolls nothing.
            const focused = document.activeElement;
            if (bar.offsetHeight > 0 && focused && focused !== document.body) {
                focused.scrollIntoView({ block: 'nearest' });
            }
        }).observe(bar);
    });
})();
