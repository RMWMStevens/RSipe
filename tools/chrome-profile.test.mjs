// Tests chrome-profile.mjs with a fake `chromium`, so it needs no Chrome. From this folder:
//   node --test chrome-profile.test.mjs
import assert from 'node:assert/strict';
import { EventEmitter } from 'node:events';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';
import { createProfile, launchChrome } from './chrome-profile.mjs';

// A chromium that records how it was started. close() fires the context's 'close' event.
function fakeChromium({ fails = false } = {}) {
    const chromium = {
        calls: [],
        async launchPersistentContext(profile, options) {
            chromium.calls.push({ profile, options, stateAtStart: fs.readFileSync(path.join(profile, 'Local State'), 'utf8') });
            if (fails) {
                throw new Error('no Chrome here');
            }
            const context = new EventEmitter();
            context.close = async () => context.emit('close');
            return context;
        },
    };
    return chromium;
}

test('the profile holds the password answer in Chrome time', () => {
    const profile = createProfile(new Date('2026-12-14T12:00:00Z'));
    try {
        const state = JSON.parse(fs.readFileSync(path.join(profile, 'Local State'), 'utf8'));
        assert.equal(state.password_manager.os_password_blank, false);
        // 2026-12-14T12:00:00Z is 13,441,723,200 s after 1601-01-01 (Date.UTC difference).
        assert.equal(state.password_manager.os_password_last_changed, '13441723200000000');
    } finally {
        fs.rmSync(profile, { recursive: true, force: true });
    }
});

test('Chrome starts with the file already in its profile, and the options are passed on', async () => {
    const chromium = fakeChromium();
    const context = await launchChrome(chromium, { locale: 'nl-NL' });
    const [call] = chromium.calls;
    assert.equal(call.options.channel, 'chrome');
    assert.equal(call.options.locale, 'nl-NL');
    assert.equal(JSON.parse(call.stateAtStart).password_manager.os_password_blank, false);
    await context.close();
});

test('the profile folder is removed when the context closes', async () => {
    const chromium = fakeChromium();
    const context = await launchChrome(chromium);
    const { profile } = chromium.calls[0];
    assert.ok(fs.existsSync(profile));
    await context.close();
    assert.ok(!fs.existsSync(profile));
});

test('the profile folder is removed and the error passes on when Chrome does not start', async () => {
    const chromium = fakeChromium({ fails: true });
    await assert.rejects(launchChrome(chromium), /no Chrome here/);
    assert.ok(!fs.existsSync(chromium.calls[0].profile));
});
