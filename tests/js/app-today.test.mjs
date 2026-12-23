// Tests rsipe.today() and rsipe.localDay() in src/RSipe.Client/wwwroot/js/app.js: a day on the
// device's clock as yyyy-MM-dd, which the client asks for because it has no time zone data. It runs
// the real file in a fake browser, with a fake clock or a set TZ. Needs only Node. From the repo
// root: node --test tests/js/*.test.mjs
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

// app.js's Date reads the process's time zone, which Node takes from TZ as soon as it is set.
function localDayIn(zone, moment) {
    const before = process.env.TZ;
    process.env.TZ = zone;
    try {
        return runApp().page.rsipe.localDay(Date.parse(moment));
    } finally {
        if (before === undefined) {
            delete process.env.TZ;
        } else {
            process.env.TZ = before;
        }
    }
}

test('localMinutes gives the time on the clock in Amsterdam, in winter and in summer', () => {
    const before = process.env.TZ;
    process.env.TZ = 'Europe/Amsterdam';
    try {
        const { localMinutes } = runApp().page.rsipe;
        assert.equal(localMinutes(Date.parse('2026-12-20T20:14:00Z')), 21 * 60 + 14);
        assert.equal(localMinutes(Date.parse('2026-07-01T22:30:00Z')), 30);
    } finally {
        if (before === undefined) {
            delete process.env.TZ;
        } else {
            process.env.TZ = before;
        }
    }
});

test('localDay gives the next day in Amsterdam late in a UTC evening, in winter and in summer', () => {
    assert.equal(localDayIn('Europe/Amsterdam', '2026-12-21T23:30:00Z'), '2026-12-22');
    assert.equal(localDayIn('Europe/Amsterdam', '2026-07-01T22:30:00Z'), '2026-07-02');
});

test('localDay gives the day before in New York early in a UTC day', () => {
    assert.equal(localDayIn('America/New_York', '2026-12-21T03:30:00Z'), '2026-12-20');
});
