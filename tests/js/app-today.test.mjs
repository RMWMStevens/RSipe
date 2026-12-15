// Tests rsipe.today() in src/RSipe.Client/wwwroot/js/app.js: the device's day as yyyy-MM-dd, which
// the week plan uses because the client has no time-zone data. It runs the real file in a fake
// browser with a fake clock. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A Date that reports the given local year, month (0 to 11) and day, whatever the real date is.
function clockAt(year, month, day) {
    return class FakeDate {
        getFullYear() { return year; }
        getMonth() { return month; }
        getDate() { return day; }
    };
}

test('today pads the month and the day of a local date', () => {
    const { page } = runApp({ globals: { Date: clockAt(2026, 0, 5) } });

    assert.equal(page.rsipe.today(), '2026-01-05');
});

test('today gives the local day, with two-digit parts as they are', () => {
    const { page } = runApp({ globals: { Date: clockAt(2026, 11, 31) } });

    assert.equal(page.rsipe.today(), '2026-12-31');
});
