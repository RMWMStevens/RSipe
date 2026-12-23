// What a tap on the "Ready in" bar does in js/app.js: the nearest handle moves (docs/features/search.md).
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

// A bar 244px wide with 10 steps: a handle's centre stands 22px in at step 0 and every 20px after it.
function open(lowAt, highAt) {
    const listeners = [];
    const { page } = runApp({
        globals: {
            Element: class {},
            Event: class {
                constructor(type, init) {
                    this.type = type;
                    this.bubbles = init?.bubbles;
                }
            },
            addEventListener: (type, listener) => listeners.push({ type, listener }),
        },
    });
    const said = [];
    const handle = (name, value) => ({
        max: '10',
        value: String(value),
        matches: selector => selector === '.range-input',
        dispatchEvent: event => said.push([name, event.type, event.bubbles]),
    });
    const low = handle('low', lowAt);
    const high = handle('high', highAt);
    const bar = {
        matches: selector => selector.split(', ').includes('.range'),
        closest: () => bar,
        querySelectorAll: () => [low, high],
        getBoundingClientRect: () => ({ left: 10, width: 244 }),
    };

    const fire = (type, target, step) => listeners.filter(entry => entry.type === type)
        .forEach(entry => entry.listener({ target, clientX: 32 + step * 20, preventDefault() {}, stopPropagation() {} }));
    const tap = (step, target = bar) => {
        fire('pointerdown', target, step);
        fire('click', target, step);
    };
    return { bar, low, high, said, fire, tap };
}

test('a tap moves the nearest handle and tells the page', () => {
    const { low, high, said, tap } = open(2, 8);

    tap(3);
    assert.equal(low.value, '3');
    tap(10);
    assert.equal(high.value, '10');
    assert.deepEqual(said, [['low', 'input', true], ['high', 'input', true]]);
});

test('two handles on one step: the side of the tap says which one moves', () => {
    const left = open(5, 5);
    left.tap(2);
    assert.deepEqual([left.low.value, left.high.value], ['2', '5']);

    const right = open(5, 5);
    right.tap(9);
    assert.deepEqual([right.low.value, right.high.value], ['5', '9']);
});

test('a tap past an end of the bar gives the end', () => {
    const { low, high, tap } = open(2, 8);

    tap(-1);
    tap(12);
    assert.deepEqual([low.value, high.value], ['0', '10']);
});

test('a drag of a handle that ends off it moves nothing', () => {
    const { bar, low, high, said, fire } = open(2, 8);

    fire('pointerdown', low, 2);
    fire('click', bar, 9);
    assert.deepEqual([low.value, high.value, said], ['2', '8', []]);
});

test('a tap on the step of a handle says nothing', () => {
    const { said, tap } = open(2, 8);

    tap(8);
    assert.deepEqual(said, []);
});
