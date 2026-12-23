// The install page on /. Picks the view for this device, offers Chrome's install dialog on Android,
// and downloads the app in the background. Loaded in the head, so the right view shows at the first
// paint. Without this script the page shows the PC view.
(() => {
    'use strict';

    const appPath = '/app/';
    const root = document.documentElement;

    // Opened as an installed app, for example from a Home Screen icon that saved this page. No view
    // matches "installed", so no install steps show while /app/ loads. The sign-in screen's link to the
    // form that asks for an invite stays on this page.
    if (window.matchMedia('(display-mode: standalone)').matches) {
        root.dataset.platform = 'installed';
        if (window.location.hash !== '#join') {
            window.location.replace(appPath);
        }
        return;
    }

    // Safari on an iPad says it is a Mac; a Mac has no touch screen.
    const userAgent = navigator.userAgent;
    const isIpad = /iPad/.test(userAgent) || (/Macintosh/.test(userAgent) && navigator.maxTouchPoints > 1);
    const isIos = isIpad || /iPhone|iPod/.test(userAgent);

    if (isIos) {
        root.dataset.platform = 'ios';
        if (isIpad) {
            root.dataset.device = 'ipad';
        }
    } else if (/Android/.test(userAgent)) {
        root.dataset.platform = 'android';
        offerInstall();
    }

    // Only on Android: on a PC, Chrome keeps its own install icon in the address bar.
    function offerInstall() {
        let installEvent = null;

        // data-install="ready" shows the Install button, "done" shows "Open RSipe" in its place.
        function showInstalled(moveFocus) {
            root.dataset.install = 'done';
            if (moveFocus) {
                document.getElementById('open-installed')?.focus();
            }
        }

        // The menu steps show again, and the focus goes to their heading. Without that, the focus
        // would fall back to the top of the page when the button hides.
        function showMenuSteps() {
            delete root.dataset.install;
            document.getElementById('menu-steps')?.focus();
        }

        window.addEventListener('beforeinstallprompt', event => {
            event.preventDefault();
            installEvent = event;
            root.dataset.install = 'ready';
        });

        window.addEventListener('appinstalled', () => {
            installEvent = null;
            showInstalled(false);
        });

        // The button is not parsed yet when this runs, so listen on the document.
        document.addEventListener('click', event => {
            if (!installEvent || !event.target.closest('#install')) {
                return;
            }
            // Chrome lets each event show its dialog once.
            const prompt = installEvent;
            installEvent = null;
            prompt.prompt()
                .then(() => prompt.userChoice)
                .then(choice => {
                    if (choice.outcome === 'accepted') {
                        showInstalled(true);
                    } else {
                        // The menu steps still work, and Chrome's own menu still offers the install.
                        showMenuSteps();
                    }
                })
                .catch(error => {
                    console.warn('RSipe could not show the install dialog.', error);
                    showMenuSteps();
                });
        });
    }

    // A Home Screen app on iPhone and iPad gets its own storage, so a download here would be lost.
    // Data Saver asks sites to download less. The options are the same as in the app's js/update.js,
    // so the app finds this registration and starts from its cache.
    window.addEventListener('load', () => {
        if (isIos || navigator.connection?.saveData || !('serviceWorker' in navigator)) {
            return;
        }
        navigator.serviceWorker.register(`${appPath}service-worker.js`, { scope: appPath, updateViaCache: 'none' })
            .catch(error => console.warn('RSipe could not download the app in the background.', error));
    });
})();
