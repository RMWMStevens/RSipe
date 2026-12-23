// Tests that app.js renews the push settings only on a device that has the freezer reminder, the invitation notices or
// the join request notices on, and only well after the start (docs/features/freezer-reminders.md). js/push.js has its own tests (push.test.mjs).
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

function start(stored) {
    const timers = [];
    runApp({ stored, globals: { setTimeout: (callback, delay) => timers.push(delay) } });
    return timers;
}

test('a device with the reminder on renews it ten seconds after the start', () => {
    assert.deepEqual(start({ 'rsipe.reminder': '1200' }), [10000]);
});

test('a device with only the invitation notices on renews them ten seconds after the start', () => {
    assert.deepEqual(start({ 'rsipe.invites': '1' }), [10000]);
});

test('a device with only the join request notices on renews them ten seconds after the start', () => {
    assert.deepEqual(start({ 'rsipe.requests': '1' }), [10000]);
});

const allOff = { 'rsipe.reminder': '', 'rsipe.invites': '', 'rsipe.requests': '' };
for (const [name, stored] of [['never on', {}], ['turned off', allOff]]) {
    test(`a device with the reminder and the notices ${name} schedules nothing`, () => {
        assert.deepEqual(start(stored), []);
    });
}
