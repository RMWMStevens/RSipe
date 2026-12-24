// Tests .github/scripts/join-stylesheets.mjs, the script that joins the client's screen
// stylesheets into css/app.css at publish. The answer key: the joined file takes the address of
// the first stylesheet index.html links, in the order the links come, and the print stylesheet
// (media="print") stays out.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import { joinStylesheets } from '../../.github/scripts/join-stylesheets.mjs';

const script = fileURLToPath(new URL('../../.github/scripts/join-stylesheets.mjs', import.meta.url));

const head = links => `<!DOCTYPE html>\n<html>\n<head>\n${links}</head>\n</html>\n`;
const screen = name => `    <link rel="stylesheet" href="css/${name}">\n`;
const print = '    <link rel="stylesheet" href="css/print.css" media="print">\n';

test('joins the screen stylesheets in the order index.html links them, into the first address', () => {
    const html = head(screen('app.css') + screen('b.css') + screen('c.css') + print);
    const texts = { 'css/app.css': 'A\n', 'css/b.css': 'B\n', 'css/c.css': 'C\n' };
    const result = joinStylesheets(html, name => texts[name]);

    assert.equal(result.css, 'A\n\nB\n\nC\n');
    assert.deepEqual(result.joined, ['css/b.css', 'css/c.css']);
    // The published index.html links the joined file once, and the print stylesheet as it was.
    assert.equal(result.html, head(screen('app.css') + print));
});

test('fails when index.html links no screen stylesheet it knows', () => {
    assert.throws(() => joinStylesheets(head(print), () => ''), /must link css\/app\.css first.*links: none/);
});

test('fails when the first screen stylesheet is not the joined file', () => {
    const html = head(screen('b.css') + screen('app.css'));
    assert.throws(() => joinStylesheets(html, () => ''), /must link css\/app\.css first.*links: css\/b\.css, css\/app\.css/);
});

test('fails when a stylesheet holds @import or @charset', () => {
    const html = head(screen('app.css') + screen('b.css'));
    assert.throws(() => joinStylesheets(html, name => (name === 'css/b.css' ? '@import "x.css";\n' : 'A\n')), /css\/b\.css holds @import or @charset/);
    assert.throws(() => joinStylesheets(html, name => (name === 'css/b.css' ? '@charset "utf-8";\n' : 'A\n')), /css\/b\.css holds @import or @charset/);
});

test('fails when a screen stylesheet link written differently stays linked after the join', () => {
    // Written with " />" the strict pattern does not take the link, and it would win over the
    // joined file in the published app only.
    const html = head(screen('app.css') + '    <link rel="stylesheet" href="css/b.css" />\n' + screen('c.css') + print);
    assert.throws(() => joinStylesheets(html, () => 'A\n'), /still links a screen stylesheet the join did not take:.*css\/b\.css/);
});

test('fails when a screen stylesheet link carries a media attribute that is not print', () => {
    // Only media="print" is exempt; media="screen" stays linked after the join and would win
    // over the joined file in the cascade.
    const html = head(screen('app.css') + '    <link rel="stylesheet" href="css/b.css" media="screen">\n' + screen('c.css') + print);
    assert.throws(() => joinStylesheets(html, () => 'A\n'), /still links a screen stylesheet the join did not take:.*css\/b\.css/);
});

test('fails when a screen stylesheet link uses unquoted attributes', () => {
    const html = head(screen('app.css') + '    <link rel=stylesheet href=css/b.css>\n' + screen('c.css') + print);
    assert.throws(() => joinStylesheets(html, () => 'A\n'), /still links a screen stylesheet the join did not take:.*css\/b\.css/);
});

test('fails when a screen stylesheet link writes the rel keyword with a capital', () => {
    // Browsers match the rel keyword case-insensitively, so the leftover check must too: the
    // strict join pattern takes only the lowercase spelling, and the link would win the cascade.
    const html = head(screen('app.css') + '    <link rel="StyleSheet" href="css/b.css">\n' + screen('c.css') + print);
    assert.throws(() => joinStylesheets(html, () => 'A\n'), /still links a screen stylesheet the join did not take:.*css\/b\.css/);
});

// The check after the join allows two links as they are written and nothing else that says
// stylesheet, so a spelling no one thought of fails too.
for (const [spelling, link] of [
    ['with a data-media="print" attribute', '<link rel="stylesheet" href="css/b.css" data-media="print">'],
    ['as an alternate stylesheet', '<link rel="alternate stylesheet" href="css/b.css" title="b">'],
    ['after a ">" in an attribute value', '<link title="a>b" rel="stylesheet" href="css/b.css">'],
    ['for print only with another file', '<link rel="stylesheet" href="css/b.css" media="print">'],
    ['over two lines', '<link\n        rel="stylesheet" href="css/b.css">'],
]) {
    test(`fails when a stylesheet link is written ${spelling}`, () => {
        const html = head(screen('app.css') + `    ${link}\n` + screen('c.css') + print);
        assert.throws(() => joinStylesheets(html, () => 'A\n'), /still links a screen stylesheet the join did not take:.*b\.css/s);
    });
}

test('the command line writes the joined file and index.html, and removes the joined-away files', () => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'join-stylesheets-test-'));
    try {
        const wwwroot = path.join(folder, 'wwwroot');
        const strip = path.join(folder, 'strip');
        fs.mkdirSync(path.join(wwwroot, 'css'), { recursive: true });
        fs.mkdirSync(path.join(strip, 'css'), { recursive: true });
        fs.writeFileSync(path.join(wwwroot, 'index.html'), head(screen('app.css') + screen('b.css') + print));
        fs.writeFileSync(path.join(strip, 'css', 'app.css'), 'A\n');
        fs.writeFileSync(path.join(strip, 'css', 'b.css'), 'B\n');

        const result = spawnSync(process.execPath, [script, wwwroot, strip], { encoding: 'utf8' });
        assert.equal(result.status, 0, result.stderr);
        assert.equal(fs.readFileSync(path.join(strip, 'css', 'app.css'), 'utf8'), 'A\n\nB\n');
        assert.equal(fs.readFileSync(path.join(strip, 'index.html'), 'utf8'), head(screen('app.css') + print));
        assert.equal(fs.existsSync(path.join(strip, 'css', 'b.css')), false);
    } finally {
        fs.rmSync(folder, { recursive: true, force: true });
    }
});

test('the command line fails with a clear message when index.html links no screen stylesheet', () => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'join-stylesheets-test-'));
    try {
        const wwwroot = path.join(folder, 'wwwroot');
        const strip = path.join(folder, 'strip');
        fs.mkdirSync(wwwroot, { recursive: true });
        fs.mkdirSync(strip, { recursive: true });
        fs.writeFileSync(path.join(wwwroot, 'index.html'), head(print));

        const result = spawnSync(process.execPath, [script, wwwroot, strip], { encoding: 'utf8' });
        assert.equal(result.status, 1);
        assert.match(result.stderr, /join-stylesheets: index\.html must link css\/app\.css first/);
    } finally {
        fs.rmSync(folder, { recursive: true, force: true });
    }
});
