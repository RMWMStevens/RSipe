// Starts Google Chrome for the scripts in tools/ with a new profile that already holds the answer to
// Chrome's password check. Chrome, like Edge, tests for an empty Windows password with a real
// sign-in at the start of every new profile, which logs a failed sign-in (event 4625), and parallel
// runs can lock the account. With the answer stored, Chrome does not test. Other systems ignore the
// file.
//
// Each tool passes its own `chromium` from its own `playwright` package, so this file imports only
// from `node:` and works from every tool folder.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

// Chrome's own time: microseconds since 1601-01-01.
function chromeTime(date) {
    return (BigInt(date.getTime()) * 1000n + 11644473600000000n).toString();
}

// A new profile folder with the `Local State` file in it. Returns its path.
export function createProfile(now = new Date()) {
    const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'rsipe-chrome-'));
    const state = { password_manager: { os_password_blank: false, os_password_last_changed: chromeTime(now) } };
    fs.writeFileSync(path.join(profile, 'Local State'), JSON.stringify(state));
    return profile;
}

function removeProfile(profile) {
    fs.rmSync(profile, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}

// Starts Chrome (channel 'chrome') with such a profile and returns its Playwright context. The
// profile folder is removed when the context closes, or at once when Chrome does not start.
// `options` go to chromium.launchPersistentContext.
export async function launchChrome(chromium, options = {}) {
    const profile = createProfile();
    try {
        const context = await chromium.launchPersistentContext(profile, { channel: 'chrome', ...options });
        context.on('close', () => removeProfile(profile));
        return context;
    } catch (error) {
        removeProfile(profile);
        throw error;
    }
}
