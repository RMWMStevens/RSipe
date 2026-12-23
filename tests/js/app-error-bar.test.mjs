// The error bar lies over the bottom of the page: app.js gives its height to the styles (--error-bar),
// so the page and the bottom bars leave that room and no focused control ends up under it.
import test from 'node:test';
import assert from 'node:assert/strict';
import { runApp } from './fake-app.mjs';

test('the height of the error bar follows the bar', () => {
    const ready = [];
    const styles = new Map();
    let resized;
    const bar = { offsetHeight: 0 };
    runApp({
        document: {
            documentElement: { lang: '', dataset: {}, style: { setProperty: (name, value) => styles.set(name, value) } },
            addEventListener: (type, listener) => type === 'DOMContentLoaded' && ready.push(listener),
            getElementById: id => id === 'blazor-error-ui' ? bar : null,
        },
        globals: {
            ResizeObserver: class {
                constructor(callback) { resized = callback; }
                observe(element) { assert.equal(element, bar); }
            },
        },
    });
    ready.forEach(listener => listener());

    bar.offsetHeight = 56;
    resized();
    assert.equal(styles.get('--error-bar'), '56px');

    bar.offsetHeight = 0;
    resized();
    assert.equal(styles.get('--error-bar'), '0px');
});
