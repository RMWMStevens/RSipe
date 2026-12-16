// Tests that app.js renews the freezer reminder only on a device that has it on, and only well after the start
// (docs/features/freezer-reminders.md). js/push.js has its own tests (push.test.mjs).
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

for (const [name, stored] of [['never on', {}], ['turned off', { 'rsipe.reminder': '' }]]) {
    test(`a device with the reminder ${name} schedules nothing`, () => {
        assert.deepEqual(start(stored), []);
    });
}
