// Tests the medians and the verdict of compare-start.mjs: node --test (in this folder).
import assert from 'node:assert/strict';
import test from 'node:test';
import { median, verdict } from './compare-start.mjs';

test('median of an odd count is the middle value', () => {
    assert.equal(median([900, 500, 700]), 700);
});

test('median of an even count is the mean of the two middle values', () => {
    assert.equal(median([500, 520, 540, 560, 580, 600, 620, 640, 660, 1000]), 590);
});

test('median of no values is an error', () => {
    assert.throws(() => median([]), /no values/);
});

test('exactly at the limit passes', () => {
    const result = verdict([500, 500, 500], [550, 550, 550], 10);
    assert.equal(result.a, 500);
    assert.equal(result.b, 550);
    assert.ok(Math.abs(result.changePercent - 10) < 1e-9);
    assert.equal(result.slower, false);
});

test('above the limit fails', () => {
    const result = verdict([500, 500, 500], [551, 551, 551], 10);
    assert.equal(result.slower, true);
});

test('a faster PR passes with a negative change', () => {
    const result = verdict([600, 610, 620], [500, 505, 510], 10);
    assert.ok(result.changePercent < 0);
    assert.equal(result.slower, false);
});

test('one slow outlier does not move the median', () => {
    const base = [500, 502, 498, 501, 499, 500, 503, 497, 500, 501];
    const pr = [500, 502, 498, 501, 499, 500, 503, 497, 500, 2000];
    assert.equal(verdict(base, pr, 10).slower, false);
});

test('a missing or bad start time is an error', () => {
    assert.throws(() => verdict([], [500], 10), /build A has a missing or bad start time/);
    assert.throws(() => verdict([500], [0], 10), /build B has a missing or bad start time/);
    assert.throws(() => verdict([500, Number.NaN], [500], 10), /build A/);
});
