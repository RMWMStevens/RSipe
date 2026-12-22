// Tests the navigation part of src/RSipe.Client/wwwroot/js/app.js: where the main places are (data-nav on <html>), the
// static shell's mark for a member, the side a new page comes from and the recipe's name in the bar. It runs the real
// file in a fake browser. Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

const base = 'http://rsipe.test/app/';

// A page with a history, a window that is wide or not, and the window listeners app.js adds.
function runPage({ stored = {}, wide = false, query = () => null } = {}) {
    let entries = [{ state: null, path: '/app/' }];
    let index = 0;
    const listeners = {};
    const changes = [];
    const wideWindow = { matches: wide, addEventListener: (type, listener) => changes.push(listener) };
    const location = {
        get pathname() { return entries[index].path; },
        get href() { return new URL(entries[index].path, base).href; },
    };
    const history = {
        get state() { return entries[index].state; },
        pushState(state, unused, url) {
            entries = [...entries.slice(0, index + 1), { state, path: new URL(url, location.href).pathname }];
            index++;
        },
        replaceState(state, unused, url) {
            entries[index] = { state, path: new URL(url, location.href).pathname };
        },
    };
    const { page, values } = runApp({
        stored,
        document: { querySelector: query },
        globals: {
            URL,
            // For the listener of app.js that stops a click on a control that is off.
            Element: class {},
            history,
            location,
            matchMedia: text => (text.includes('840px') ? wideWindow : { matches: false, addEventListener: () => {} }),
            addEventListener: (type, listener) => (listeners[type] ??= []).push(listener),
        },
    });
    const fire = (type, event = {}) => (listeners[type] ?? []).forEach(listener => listener(event));
    let count = 0;
    return {
        page,
        values,
        data: page.document.documentElement.dataset,
        // As Blazor does: its state holds the number of the entry.
        push: path => page.history.pushState({ _index: ++count, userState: null }, '', path),
        replace: path => page.history.replaceState({ _index: count, userState: null }, '', path),
        go(delta) {
            index += delta;
            count = entries[index].state?._index ?? 0;
            fire('popstate');
        },
        // A tap on a link with this class.
        tap(name) {
            const link = { matches: selector => selector.split(',').some(one => one.trim() === `.${name}`) };
            fire('click', { target: { closest: () => link, matches: () => false } });
        },
        fire,
        turnWide(to) {
            wideWindow.matches = to;
            changes.forEach(change => change());
        },
    };
}

const places = [
    { name: 'nothing stored in a narrow window', stored: {}, wide: false, nav: 'bottom', choice: 'bottom' },
    { name: 'the top bar stored', stored: { 'rsipe.navigation': 'top' }, wide: false, nav: undefined, choice: 'top' },
    { name: 'an unknown value', stored: { 'rsipe.navigation': 'left' }, wide: false, nav: 'bottom', choice: 'bottom' },
    { name: 'a wide window', stored: {}, wide: true, nav: undefined, choice: 'bottom' },
];

for (const { name, stored, wide, nav, choice } of places) {
    test(`${name} gives data-nav ${nav}`, () => {
        const { data, page } = runPage({ stored, wide });

        assert.equal(data.nav, nav);
        assert.equal(page.rsipe.theme.navigation(), choice);
    });
}

test('a pick applies at once and is stored', () => {
    const { data, page, values } = runPage();

    page.rsipe.theme.chooseNavigation('top');
    assert.equal(data.nav, undefined);
    assert.equal(values.get('rsipe.navigation'), 'top');

    page.rsipe.theme.chooseNavigation('bottom');
    assert.equal(data.nav, 'bottom');
});

test('the open app follows the size of the window', () => {
    const { data, turnWide } = runPage();

    turnWide(true);
    assert.equal(data.nav, undefined);
    turnWide(false);
    assert.equal(data.nav, 'bottom');
});

test('only a device kept as signed in has data-member', () => {
    assert.equal(runPage({ stored: { 'rsipe.account': 'in\nMember\n4\nSam' } }).data.member, '');
    assert.equal(runPage({ stored: { 'rsipe.account': 'out' } }).data.member, undefined);
    assert.equal(runPage().data.member, undefined);
});

test('the first page has no way, and a new page comes forward', () => {
    const { data, push } = runPage();
    assert.equal(data.way, undefined);

    push('/app/recipes/1');
    assert.equal(data.way, 'forward');
});

test('the Back of the phone goes back, and Forward forward', () => {
    const { data, push, go } = runPage();
    push('/app/recipes/1');
    push('/app/recipes/1/cook');

    go(-1);
    assert.equal(data.way, 'back');
    go(-1);
    assert.equal(data.way, 'back');
    go(1);
    assert.equal(data.way, 'forward');
});

test('a tap on Back or on the title goes back, also when it pushes the address', () => {
    for (const link of ['back-link', 'app-title']) {
        const { data, push, tap } = runPage();
        push('/app/recipes/1');

        tap(link);
        push('/app/week');
        assert.equal(data.way, 'back', link);
    }
});

test('a tap in the bottom bar is a switch, also when it goes back in the history', () => {
    const { data, push, go, tap } = runPage();

    tap('tab');
    push('/app/week');
    assert.equal(data.way, 'switch');

    tap('tab');
    go(-1);
    assert.equal(data.way, 'switch');
});

test('a tap counts for one move only', () => {
    const { data, push, go, tap } = runPage();
    push('/app/week');

    // The tab of the page that shows: no move.
    tap('tab');
    push('/app/week');
    go(-2);
    assert.equal(data.way, 'back');
});

test('a replace to another page goes forward, and one to the same page changes nothing', () => {
    const { data, push, replace, tap } = runPage();
    push('/app/recipes/1');
    tap('back-link');
    push('/app/');

    replace('/app/');
    assert.equal(data.way, 'back');
    replace('/app/recipes/2');
    assert.equal(data.way, 'forward');
});

// The bar's title shows once the large title's end is above the bar's.
test('a scroll shows the name in the bar only when the large title is under it', () => {
    const shown = [];
    let headingBottom = 120;
    const barTitle = {
        classList: { toggle: (name, on) => shown.push([name, on]) },
        parentElement: { getBoundingClientRect: () => ({ bottom: 60 }) },
    };
    const heading = { getBoundingClientRect: () => ({ bottom: headingBottom }) };
    const { fire } = runPage({ query: selector => (selector === '.bar-title' ? barTitle : selector === '.app-main h1' ? heading : null) });

    fire('scroll');
    headingBottom = 40;
    fire('scroll');

    assert.deepEqual(shown, [['bar-title-on', false], ['bar-title-on', true]]);
});
