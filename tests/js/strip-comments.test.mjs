// Tests .github/scripts/strip-comments.mjs, the script that strips the comments from the
// client's wwwroot CSS and JS at publish. The answer key: code, strings, template literals and
// regex literals stay byte for byte, and only comments go.
// Needs only Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';
import { stripCss, stripJs } from '../../.github/scripts/strip-comments.mjs';

const script = fileURLToPath(new URL('../../.github/scripts/strip-comments.mjs', import.meta.url));

// Runs the script itself, for the command line modes that exit the process.
function run(args) {
    return spawnSync(process.execPath, [script, ...args], { encoding: 'utf8' });
}

// Built from parts: a literal // in this file would read as commented-out code.
const LC = '/' + '/';

test('stripJs removes a line comment but keeps the code before it', () => {
    assert.equal(stripJs(`a(); ${LC} note\nb();\n`), 'a(); \nb();\n');
});

test('stripJs drops a line that held only a comment, newline included', () => {
    assert.equal(stripJs(`${LC} only\nx();\n`), 'x();\n');
    assert.equal(stripJs(`x();\n${LC} only`), 'x();\n');
    assert.equal(stripJs(`x();\n   ${LC} only\ny();\n`), 'x();\ny();\n');
});

test('stripJs drops a block comment that spans whole lines', () => {
    const source = 'function f() {\n  /*\n   * note\n   */\n  return 1;\n}\n';
    assert.equal(stripJs(source), 'function f() {\n  return 1;\n}\n');
});

test('stripJs keeps blank lines that were blank in the source', () => {
    assert.equal(stripJs(`a();\n\n${LC} note\n\nb();\n`), 'a();\n\n\nb();\n');
});

test('stripJs leaves comment marks inside strings alone', () => {
    assert.equal(stripJs(`const q = "${LC} not";\nconst u = 'https:${LC}example.test/a';\n`),
        `const q = "${LC} not";\nconst u = 'https:${LC}example.test/a';\n`);
    assert.equal(stripJs("const s = '/* not */';\n"), "const s = '/* not */';\n");
});

test('stripJs leaves comment marks inside template literals alone, also in nested ${}', () => {
    const source = `const t = \`a ${LC} b \${ x /* gone */ y } c \${\`d \${ z }\`} e\`;\n`;
    assert.equal(stripJs(source), `const t = \`a ${LC} b \${ x  y } c \${\`d \${ z }\`} e\`;\n`);
});

test('stripJs strips a comment inside a ${} substitution', () => {
    assert.equal(stripJs(`const t = \`a \${ x ${LC} gone\n y } b\`;\n`), 'const t = `a ${ x \n y } b`;\n');
});

test('stripJs tells regex literals from division', () => {
    // A regex after = and after return; a division after a name, a closing bracket and ++.
    const source = 'const r = /\\/*x/;\nconst s = /[/]/;\nconst q = a / b;\nconst w = (a + b) / c;\nconst v = x++ / 2;\nfunction f() { return /ab+c/.test(s); }\n';
    assert.equal(stripJs(source), source);
});

test('stripJs allows a regex after a control-flow condition', () => {
    // A ) that closed an if, while, for or with condition starts a statement body, so a /
    // after it begins a regex, also when the condition holds a ] or a nested ( ). A ) after
    // a call or a plain group still divides.
    const source = 'if (a) /\\//.test(b);\nif (a[0]) /[/]/.test(b);\nwhile (a) /\\/*x/.test(b);\nfor (;;) /x/.test(b);\nwith (a) /x/.test(b);\nif ((a)) /\\//.test(b);\nconst w = (a + b) / c;\nfoo(a) / 2;\nfunction f() { return (a) / b; }\n';
    assert.equal(stripJs(source), source);
    // A comment between the ) and the regex goes, the regex stays.
    assert.equal(stripJs('if (a) /* note */ /\\//.test(b);\n'), 'if (a)  /\\//.test(b);\n');
});

test('stripJs allows a regex after a for await condition', () => {
    // The condition of for await is control flow too, even with the word await inside it:
    // a / after the closing paren begins a regex, not a division.
    const source = 'async function f() { for await (const x of y) /[/*]/.test(x); }\n';
    assert.equal(stripJs(source), source);
    // A comment between the ) and the regex goes, the regex stays.
    assert.equal(stripJs('async function f() { for await (const x of y) /* note */ /[/*]/.test(x); }\n'),
        'async function f() { for await (const x of y)  /[/*]/.test(x); }\n');
});

test('stripJs treats a name after a dot as a property, not a keyword', () => {
    // After a dot the keyword sets do not apply: in x.if(a) / 2 the ( is a call, not an if
    // condition, so the / divides; so do x.return / 2 and x.delete / 2 (a property name never
    // starts a regex).
    const source = `x.if(a) / 2; ${LC} note\nx.while(a) / 2;\nx.for(a) / 2;\nx.with(a) / 2;\nx.return / 2; ${LC} note\nx.delete / 2;\n`;
    assert.equal(stripJs(source), 'x.if(a) / 2; \nx.while(a) / 2;\nx.for(a) / 2;\nx.with(a) / 2;\nx.return / 2; \nx.delete / 2;\n');
});

test('stripJs keeps a regex after a keyword that follows a spread', () => {
    // The dots of a spread are not a member-access dot, so a keyword after the spread keeps
    // its own status: a slash after yield there begins a regex, and a comment mark inside
    // that regex is not a comment that eats the rest of the file.
    const source = 'function* g() { const a = [...yield /a\\/*b/]; }\n';
    assert.equal(stripJs(source), source);
    // A real comment after the regex still goes.
    assert.equal(stripJs('function* g() { const a = [...yield /a\\/*b/]; } /* note */\n'),
        'function* g() { const a = [...yield /a\\/*b/]; } \n');
});

test('stripJs keeps a comment that must stay', () => {
    assert.equal(stripJs('/*! license */\nx();\n'), '/*! license */\nx();\n');
    assert.equal(stripJs('/* @license MIT */\nx();\n'), '/* @license MIT */\nx();\n');
    assert.equal(stripJs(`${LC} @preserve reason\nx();\n`), `${LC} @preserve reason\nx();\n`);
    assert.equal(stripJs(`x();\n${LC}# sourceMappingURL=app.js.map\n`), `x();\n${LC}# sourceMappingURL=app.js.map\n`);
});

test('stripJs is idempotent', () => {
    const source = `${LC} a\nconst r = /x/; ${LC} b\n/* c */\nconst t = \`d \${ e }\`;\n`;
    assert.equal(stripJs(stripJs(source)), stripJs(source));
});

test('stripCss removes a comment but keeps the rule around it', () => {
    assert.equal(stripCss('a { /* x */ color: red; }\n'), 'a {  color: red; }\n');
});

test('stripCss drops a line that held only a comment', () => {
    assert.equal(stripCss('/* head\n * note\n */\na { color: red; }\n'), 'a { color: red; }\n');
});

test('a comment between two words leaves them apart, and a line break in one stays', () => {
    assert.equal(stripJs('return/* c */x;\n'), 'return x;\n');
    assert.equal(stripJs('return /* a\n b */ x;\n'), 'return \n x;\n');
    assert.equal(stripCss('a { margin:0/**/auto; }\n'), 'a { margin:0 auto; }\n');
    assert.equal(stripCss('.a/**/.b { color: red; }\n'), '.a.b { color: red; }\n');
});

test('stripCss leaves comment marks inside strings alone, and a // in url()', () => {
    const source = `a { content: "/*"; background: url(https:${LC}example.test/x.png); }\n`;
    assert.equal(stripCss(source), source);
});

test('stripCss keeps a comment that must stay', () => {
    assert.equal(stripCss('/*! license */\na { color: red; }\n'), '/*! license */\na { color: red; }\n');
    assert.equal(stripCss('/* @preserve reason */\na { color: red; }\n'), '/* @preserve reason */\na { color: red; }\n');
});

test('stripCss is idempotent', () => {
    const source = '/* a */\na { /* b */ color: red; }\n\n/* c */\n';
    assert.equal(stripCss(stripCss(source)), stripCss(source));
});

// --- The command line modes ---

test('--file strips one script in place, and it still parses', () => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'strip-comments-test-'));
    try {
        const file = path.join(folder, 'dotnet.native.js');
        fs.writeFileSync(file, `${LC} note\nx();\n`);
        const result = run(['--file', file]);
        assert.equal(result.status, 0, result.stderr);
        assert.equal(fs.readFileSync(file, 'utf8'), 'x();\n');
    } finally {
        fs.rmSync(folder, { recursive: true, force: true });
    }
});

test('--file refuses a file that does not exist', () => {
    const result = run(['--file', path.join(os.tmpdir(), 'strip-comments-missing.js')]);
    assert.equal(result.status, 2);
    assert.match(result.stderr, /needs a file that exists/);
});

test('--check fails on an unstripped dotnet.native.x.js, even under the skipped _framework', () => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'strip-comments-test-'));
    try {
        fs.mkdirSync(path.join(folder, '_framework'));
        fs.writeFileSync(path.join(folder, '_framework', 'dotnet.native.x.js'), `${LC} note\nx();\n`);
        const result = run(['--check', folder, '_framework', 'dotnet.native.']);
        assert.equal(result.status, 1);
        assert.match(result.stdout, /dotnet\.native\.x\.js: still holds a removable comment/);
    } finally {
        fs.rmSync(folder, { recursive: true, force: true });
    }
});

test('--check passes a folder whose only commented file is skipped and not excepted', () => {
    const folder = fs.mkdtempSync(path.join(os.tmpdir(), 'strip-comments-test-'));
    try {
        fs.mkdirSync(path.join(folder, '_framework'));
        fs.writeFileSync(path.join(folder, '_framework', 'dotnet.runtime.x.js'), `${LC} note\nx();\n`);
        const result = run(['--check', folder, '_framework', 'dotnet.native.']);
        assert.equal(result.status, 0, result.stderr);
        assert.match(result.stdout, /no comments found/);
    } finally {
        fs.rmSync(folder, { recursive: true, force: true });
    }
});
