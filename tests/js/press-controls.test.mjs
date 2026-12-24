// Tests that a long press on a control does not select its text, and that a long press or a right-click on a
// control, a link or a picture opens no browser menu: the rule in src/RSipe.Client/wwwroot/css/app.css that
// marks the controls (--press-control), and the contextmenu listener in src/RSipe.Client/wwwroot/js/app.js.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import { runApp } from './fake-app.mjs';

const clientRoot = new URL('../../src/RSipe.Client/', import.meta.url);
const appCss = fs.readFileSync(new URL('wwwroot/css/app.css', clientRoot), 'utf8');

// Classes on a link, label or clickable element that are not controls, so the rule leaves them out: the
// text stays selectable, or there is no text. Add a class here only when its text is content or a text link.
// A link has no browser menu either way: the contextmenu listener stops it on every a[href].
const notControls = new Map([
    ['source-badge', 'a text link to the recipe source: selectable with a mouse, no browser menu'],
    ['shopping-recipe-name', 'a text link in the shopping list'],
    ['week-recipe', 'a text link to the recipe in a day of the week page'],
    ['offer-source', 'a text link to the offers\' source in the week plan'],
    ['cook-line', 'an ingredient or step line in cooking mode: content text'],
    ['field-label', 'the label of a text field'],
    ['minutes-label', 'the label of a minutes field'],
    ['note', 'a label that holds a note: content text'],
    ['menu-backdrop', 'the empty area behind a menu: no text'],
    ['sheet', 'a dialog that closes on a click on its backdrop: its text is content'],
]);

// The selectors of the rule that sets --press-control.
function ruleSelectors() {
    const css = appCss.replace(/\/\*[\s\S]*?\*\//g, '');
    const match = css.match(/([^{}]*)\{[^{}]*--press-control: 1;/);
    assert.ok(match, 'app.css has no rule that sets --press-control: 1');
    return match[1].split(',').map(selector => selector.trim()).filter(Boolean);
}

// Each opening tag of a .razor file: its name, and its attributes as text. An attribute value that
// starts with @( ends at the matching ), because it can hold quotes and > itself.
function* tagsOf(source) {
    for (const start of source.matchAll(/<([a-zA-Z][\w.]*)(?=[\s/>])/g)) {
        let i = start.index + start[0].length;
        let attributes = '';
        while (i < source.length && source[i] !== '>') {
            if (source[i] === '=' && source[i + 1] === '"') {
                const valueStart = i + 2;
                let end;
                if (source.startsWith('@(', valueStart)) {
                    let depth = 0;
                    end = valueStart + 1;
                    do {
                        depth += source[end] === '(' ? 1 : source[end] === ')' ? -1 : 0;
                        end++;
                    } while (depth > 0 && end < source.length);
                } else {
                    end = source.indexOf('"', valueStart);
                }
                attributes += source.slice(i, end + 1);
                i = end + 1;
            } else {
                attributes += source[i];
                i++;
            }
        }
        yield { name: start[1], attributes };
    }
}

// The class names of an attribute text: the plain ones, and the string literals inside @( ).
function classesOf(attributes) {
    const value = attributes.match(/\sclass="((?:@\((?:[^()]|\([^()]*\))*\)|[^"])*)"/)?.[1];
    if (value === undefined) {
        return [];
    }
    const literals = [...value.matchAll(/"([^"]*)"/g)].map(literal => literal[1]);
    const plain = value.replace(/@\((?:[^()]|\([^()]*\))*\)/g, ' ');
    return [...plain.split(/\s+/), ...literals.flatMap(literal => literal.split(/\s+/))].filter(Boolean);
}

function razorFiles(folder) {
    return fs.readdirSync(folder, { withFileTypes: true }).flatMap(entry => {
        const path = new URL(entry.name + (entry.isDirectory() ? '/' : ''), folder);
        return entry.isDirectory() ? razorFiles(path) : entry.name.endsWith('.razor') ? [path] : [];
    });
}

// The links, labels and clickable elements. An element with a role (tab, option) is covered by the role in the rule.
function candidates() {
    const found = [];
    for (const file of razorFiles(clientRoot)) {
        for (const tag of tagsOf(fs.readFileSync(file, 'utf8'))) {
            const clickable = /\s@onclick="/.test(tag.attributes);
            const hasCoveredRole = /\srole="(tab|option)"/.test(tag.attributes);
            if ((['a', 'label'].includes(tag.name) || clickable) && !hasCoveredRole) {
                found.push({ file: file.pathname.split('/src/RSipe.Client/').pop(), tag: tag.name, classes: classesOf(tag.attributes) });
            }
        }
    }
    return found;
}

test('the rule marks the controls of the app and names every class it covers', () => {
    const selectors = ruleSelectors();
    for (const selector of ['button', '.food-block summary', '[role="tab"]', '[role="option"]', '.button', '.chip', '.nav-card', '.recipe-card']) {
        assert.ok(selectors.includes(selector), `the rule should list ${selector}`);
    }
    assert.ok(!selectors.includes('summary'), 'a bare summary would also cover the shopping list lines, which hold ingredient text');
    const css = appCss.replace(/\/\*[\s\S]*?\*\//g, '');
    const block = css.match(/\{([^{}]*--press-control: 1;[^{}]*)\}/)[1];
    for (const declaration of ['-webkit-user-select: none', 'user-select: none', '-webkit-touch-callout: none']) {
        assert.ok(block.includes(declaration), `the rule should set ${declaration}`);
    }
    // The tap box is off for the whole page, so a control inherits it.
    assert.match(css, /\bhtml \{\s*-webkit-tap-highlight-color: transparent;/);
});

test('on a touch screen only fields and the text of a recipe can be selected', () => {
    const css = appCss.replace(/\/\*[\s\S]*?\*\//g, '');
    const touch = css.match(/@media \(pointer: coarse\) \{\s*html \{([^}]*)\}\s*([^{}]*)\{([^}]*)\}/);
    assert.ok(touch[1].includes('user-select: none'));
    assert.ok(touch[3].includes('user-select: text'));
    assert.deepEqual(touch[2].split(',').map(selector => selector.trim()),
        ['input', 'textarea', '.recipe-text', '.recipe-description', '.ingredient-lines', '.cook-lines']);
    for (const file of ['Components/RecipeTitle.razor', 'Components/CookingTopBar.razor', 'Components/StepText.razor',
        'Components/RecipeIngredientList.razor', 'Components/CookingIngredients.razor']) {
        assert.match(fs.readFileSync(new URL(file, clientRoot), 'utf8'), /class="(ingredient-section )?recipe-text"/, file);
    }
});

test('every link, label and clickable element with a class in a .razor file is a covered control or a listed text', () => {
    const covered = new Set(ruleSelectors().filter(selector => /^\.[\w-]+$/.test(selector)).map(selector => selector.slice(1)));
    const found = candidates();
    // A parser that finds nothing would pass for the wrong reason.
    assert.ok(found.length > 40, `found only ${found.length} candidates`);
    assert.ok(found.some(item => item.classes.includes('nav-card')) && found.some(item => item.classes.includes('recipe-card')));

    const unknown = found
        .filter(item => item.tag !== 'button' && item.classes.length > 0)
        .filter(item => !item.classes.some(name => covered.has(name) || notControls.has(name)))
        .map(item => `${item.file}: <${item.tag} class="${item.classes.join(' ')}">`);
    assert.deepEqual(unknown, [], 'Add each class to the rule in app.css (a control), or to notControls in this test (text)');

    const used = new Set(found.flatMap(item => item.classes));
    const stale = [...notControls.keys()].filter(name => !used.has(name));
    assert.deepEqual(stale, [], 'notControls lists a class that no .razor file uses any more');
});

// Runs app.js once in a fake page. computedStyle(target) returns what getComputedStyle reads for it.
function runPage(computedStyle) {
    const listeners = {};
    // closest() finds the link or picture the element is, or is inside (inLink).
    class Element {
        closest(selector) {
            assert.equal(selector, 'a[href], img');
            return this.inLink ? this : null;
        }
    }
    runApp({
        document: { addEventListener: (type, listener) => { listeners[type] = listener; } },
        globals: { Element, getComputedStyle: target => ({ getPropertyValue: name => computedStyle(target, name) }) },
    });
    return { listeners, Element };
}

function contextMenuEvent(target) {
    return { target, defaultPrevented: false, preventDefault() { this.defaultPrevented = true; } };
}

test('the context menu is stopped on a control, a link and a picture, and on what is inside them, not on text', () => {
    const { listeners, Element } = runPage((target, name) => {
        assert.equal(name, '--press-control');
        return target.inControl ? ' 1' : '';
    });
    const inButton = Object.assign(new Element(), { inControl: true });
    // A text link, the text inside it, or a picture: closest('a[href], img') finds each.
    const inLinkOrPicture = Object.assign(new Element(), { inLink: true });
    const inText = new Element();

    for (const [target, prevented] of [[inButton, true], [inLinkOrPicture, true], [inText, false], [{ nodeType: 3 }, false]]) {
        const event = contextMenuEvent(target);
        listeners.contextmenu(event);
        assert.equal(event.defaultPrevented, prevented);
    }
});
