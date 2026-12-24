// Strips comments from the CSS and JS files of the client's wwwroot at publish time, so the
// shipped files shrink (docs/features/download-size.md). Only comments go: code,
// strings, template literals and regex literals stay byte for byte, and so do the comments that
// must stay (/*! and @license/@preserve headers, sourceMappingURL lines). Blank lines stay; a
// line that held only a comment goes with it.
//
// Usage:
//   node strip-comments.mjs <source dir> <output dir>   strip every .css and .js file, mirroring
//                                                       the folder structure, and check that each
//                                                       stripped .js still parses (node --check)
//   node strip-comments.mjs --file <file>               strip one .css or .js file in place, and
//                                                       check that a stripped .js still parses
//   node strip-comments.mjs --check <dir> [skip] [except]
//                                                     report every .css and .js file that still
//                                                       holds a removable comment; exit 1 if any.
//                                                       Files whose path holds <skip> are left out
//                                                       (the SDK's own _framework scripts), unless
//                                                       their path also holds <except> (the
//                                                       published dotnet.native.*.js, which the
//                                                       publish strips itself).
//
// No packages: Node's own modules only. CI's runner has Node for the tests in tests/js/.

import { readdirSync, readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { join, relative, dirname } from 'node:path';
import { pathToFileURL } from 'node:url';
import { spawnSync } from 'node:child_process';

// A comment stays when it starts with /*! or holds @license or @preserve, and a line comment
// that names a source map stays. Case-insensitive on the tags, as licence headers vary.
function keepsComment(text, isBlock) {
    if (isBlock && text.startsWith('/*!')) return true;
    const lower = text.toLowerCase();
    if (lower.includes('@license') || lower.includes('@preserve')) return true;
    if (!isBlock && /sourceMappingURL=/.test(text)) return true;
    return false;
}

// The SDK stamps this line onto the published service-worker.js itself
// (UpdateServiceWorkerFileWithVersion), after any strip can run. It ships on main too, so the
// check mode does not count it.
const SDK_VERSION_STAMP = /^\/\* Manifest version: .* \*\/\r?\n/;

// Strips the comments of one CSS file. CSS has /* */ comments and strings, so strings are lexed.
// Quote a url() that holds /*.
export function stripCss(source) {
    return stripWith(source, lexCss);
}

// Strips the comments of one JS file. The lexer walks strings, template literals (with nested
// ${}), regex literals and comments, so a // or /* inside any of them is left alone.
export function stripJs(source) {
    return stripWith(source, lexJs, { prev: 'start', stack: [], parens: [], lastWord: null });
}

// Generic driver: lex source into code and comment spans, then rebuild the text without the
// removable comments. A comment takes its whole line when nothing but whitespace surrounds it;
// otherwise only the comment characters go.
function stripWith(source, lex, state) {
    const spans = [];
    let i = 0;
    while (i < source.length) {
        const next = lex(source, i, state);
        if (next.end <= i) { i++; continue; } // safety: always advance
        spans.push({ start: i, end: next.end, comment: next.comment, keep: next.keep });
        i = next.end;
    }

    let out = '';
    let cursor = 0;
    for (const span of spans) {
        if (span.end <= cursor) continue; // inside a line a comment took with it
        const start = Math.max(span.start, cursor);
        if (start > cursor) out += source.slice(cursor, start);
        if (!span.comment || span.keep) {
            out += source.slice(start, span.end);
            cursor = span.end;
            continue;
        }
        if (span.start < cursor) continue;

        // Removable comment. Does it leave its line(s) empty?
        const lineStart = source.lastIndexOf('\n', span.start - 1) + 1;
        let lineEnd = source.indexOf('\n', span.end);
        if (lineEnd === -1) lineEnd = source.length;
        const before = source.slice(lineStart, span.start);
        const after = source.slice(span.end, lineEnd);
        if (/^\s*$/.test(before) && /^\s*$/.test(after)) {
            // The line(s) held only this comment: drop them, newline included. Remove the
            // whitespace already emitted for the first line.
            out = out.slice(0, out.length - (span.start - lineStart));
            cursor = lineEnd < source.length ? lineEnd + 1 : lineEnd;
        } else {
            // Only the comment characters go; the surrounding text and whitespace stay. A line break
            // inside the comment stays, as JS reads "return" and a line break as a full statement. A
            // space takes its place where two words would join (return/**/x, margin:0/**/auto), and
            // nowhere else: in CSS .a/**/.b is one selector, not two.
            if (source.slice(span.start, span.end).includes('\n')) out += '\n';
            else if (/[\w$%+-]$/.test(before) && /^[\w$+-]/.test(after)) out += ' ';
            cursor = span.end;
        }
    }
    if (cursor < source.length) out += source.slice(cursor);
    return out;
}

// CSS lexer: returns the next span from index i. Comment spans carry comment: true.
function lexCss(source, i) {
    const ch = source[i];
    if (ch === '/' && source[i + 1] === '*') {
        const end = source.indexOf('*/', i + 2);
        const stop = end === -1 ? source.length : end + 2;
        const text = source.slice(i, stop);
        return { end: stop, comment: true, keep: keepsComment(text, true) };
    }
    if (ch === '"' || ch === "'") {
        let j = i + 1;
        while (j < source.length) {
            if (source[j] === '\\') { j += 2; continue; }
            if (source[j] === ch) { j++; break; }
            j++;
        }
        return { end: j, comment: false };
    }
    // Code: advance to the next interesting character.
    let j = i + 1;
    while (j < source.length && source[j] !== '/' && source[j] !== '"' && source[j] !== "'") j++;
    return { end: j, comment: false };
}

// Keywords after which a / starts a regex, not a division.
const REGEX_AFTER_KEYWORD = new Set([
    'return', 'typeof', 'instanceof', 'in', 'of', 'new', 'delete', 'void', 'throw',
    'case', 'do', 'else', 'yield', 'await',
]);

// Keywords whose parenthesized condition starts a statement body: a / after the closing
// paren begins a regex, not a division (if (a) /x/.test(b)).
const CONTROL_FLOW_KEYWORDS = new Set(['if', 'while', 'for', 'with']);

// JS lexer. Returns the next span from index i; comment spans carry comment: true and keep.
// state.prev tracks the last token for regex vs division; state.stack holds the open template
// literals ('template') and their ${ ... } substitutions ({ subst: true, braceDepth }).
// state.parens holds one entry per open paren, true when a control-flow keyword came before
// it; state.lastWord is the last name lexed, so the paren branch can see it, or the mark '.'
// when a dot came last (a name after a dot is a property, not a keyword). Comments and
// whitespace leave prev and lastWord alone.
function lexJs(source, i, state) {
    const top = state.stack[state.stack.length - 1];
    if (top === 'template') return lexTemplateText(source, i, state);

    const ch = source[i];
    const next = source[i + 1];

    if (ch === '/' && next === '/') {
        let end = source.indexOf('\n', i + 2);
        if (end === -1) end = source.length;
        const text = source.slice(i, end);
        return { end, comment: true, keep: keepsComment(text, false) };
    }
    if (ch === '/' && next === '*') {
        const close = source.indexOf('*/', i + 2);
        const end = close === -1 ? source.length : close + 2;
        const text = source.slice(i, end);
        return { end, comment: true, keep: keepsComment(text, true) };
    }
    if (ch === '"' || ch === "'") {
        let j = i + 1;
        while (j < source.length) {
            if (source[j] === '\\') { j += 2; continue; }
            if (source[j] === ch) { j++; break; }
            if (source[j] === '\n') break; // unterminated: node --check reports it
            j++;
        }
        state.prev = 'value';
        state.lastWord = null;
        return { end: j, comment: false };
    }
    if (ch === '`') {
        state.stack.push('template');
        state.prev = 'operator';
        state.lastWord = null;
        return { end: i + 1, comment: false };
    }
    if (ch === '/') {
        // Regex or division? A regex follows an operator, a keyword like return, or the start;
        // a division follows a value, a name, a number or a closing bracket.
        state.lastWord = null;
        if (regexAllowed(state.prev)) {
            const end = lexRegex(source, i);
            if (end !== -1) {
                state.prev = 'value';
                return { end, comment: false };
            }
        }
        state.prev = 'operator';
        return { end: i + 1, comment: false };
    }
    if (/[A-Za-z_$]/.test(ch)) {
        let j = i + 1;
        while (j < source.length && /[A-Za-z0-9_$]/.test(source[j])) j++;
        const word = source.slice(i, j);
        if (state.lastWord === '.') {
            // A name after a dot is a property, not a keyword, so the keyword sets do not
            // apply: in x.if(a) / 2 the ( is a call and the / divides, and x.return / 2
            // divides too.
            state.prev = 'value';
            state.lastWord = null;
        } else if (word === 'await' && state.lastWord === 'for') {
            // for await ( ... ) is a control-flow condition too; keep 'for' as the word the
            // ( sees, so its ) starts a statement body like the other control-flow parens.
            state.prev = 'operator';
        } else {
            state.prev = REGEX_AFTER_KEYWORD.has(word) ? 'operator' : 'value';
            state.lastWord = word;
        }
        return { end: j, comment: false };
    }
    if (/[0-9]/.test(ch)) {
        let j = i + 1;
        while (j < source.length && /[0-9a-fA-FxXoObB._]/.test(source[j])) j++;
        state.prev = 'value';
        state.lastWord = null;
        return { end: j, comment: false };
    }
    if (ch === '(') {
        state.parens.push(CONTROL_FLOW_KEYWORDS.has(state.lastWord));
        state.prev = 'operator';
        state.lastWord = null;
        return { end: i + 1, comment: false };
    }
    if (ch === ')') {
        // A paren that closed an if, while, for or with condition starts a statement body,
        // so a / after it begins a regex; any other ) is a value, and a / after it divides.
        const controlFlow = state.parens.length > 0 ? state.parens.pop() : false;
        state.prev = controlFlow ? 'operator' : 'value';
        state.lastWord = null;
        return { end: i + 1, comment: false };
    }
    if (ch === ']') {
        state.prev = 'value';
        state.lastWord = null;
        return { end: i + 1, comment: false };
    }
    if (ch === '{') {
        if (top && top.subst) top.braceDepth++;
        state.prev = 'operator';
        state.lastWord = null;
        return { end: i + 1, comment: false };
    }
    if (ch === '}') {
        if (top && top.subst) {
            if (top.braceDepth === 0) {
                state.stack.pop(); // the } closes the ${ ... }; template text follows
            } else {
                top.braceDepth--;
            }
        }
        state.prev = 'operator';
        state.lastWord = null;
        return { end: i + 1, comment: false };
    }
    if ((ch === '+' || ch === '-') && next === ch) {
        state.prev = 'value'; // x++ / 2 divides
        state.lastWord = null;
        return { end: i + 2, comment: false };
    }
    if (ch === '.' && source[i + 1] !== '.' && source[i - 1] !== '.') {
        // The mark for the word branch above: a name after a member-access dot is a property.
        // The dots of a spread ... are not member access, so they fall through to the
        // punctuator branch below and a keyword after the spread keeps its own status (a regex
        // may follow it). Any other token replaces the mark; whitespace and comments leave it.
        state.prev = 'operator';
        state.lastWord = '.';
        return { end: i + 1, comment: false };
    }
    if (/\s/.test(ch)) {
        return { end: i + 1, comment: false };
    }
    // Any other punctuator: an operator position, so a / after it starts a regex.
    state.prev = 'operator';
    state.lastWord = null;
    return { end: i + 1, comment: false };
}

function regexAllowed(prev) {
    return prev === 'operator' || prev === 'start';
}

// Lexes template literal text from index i: escapes, the closing backtick and the ${ that opens
// a substitution (which the main lexer then walks as full JS, comments included).
function lexTemplateText(source, i, state) {
    let j = i;
    while (j < source.length) {
        const ch = source[j];
        if (ch === '\\') { j += 2; continue; }
        if (ch === '`') {
            state.stack.pop();
            state.prev = 'value';
            state.lastWord = null;
            return { end: j + 1, comment: false };
        }
        if (ch === '$' && source[j + 1] === '{') {
            state.stack.push({ subst: true, braceDepth: 0 });
            state.prev = 'operator';
            state.lastWord = null;
            return { end: j + 2, comment: false };
        }
        j++;
    }
    return { end: j, comment: false };
}

// Walks a regex literal starting at the / at i. Returns -1 when it does not look like one.
function lexRegex(source, i) {
    let j = i + 1;
    let inClass = false;
    while (j < source.length) {
        const ch = source[j];
        if (ch === '\\') { j += 2; continue; }
        if (ch === '\n') return -1; // a regex never spans a line: not a regex after all
        if (ch === '[') { inClass = true; j++; continue; }
        if (ch === ']') { inClass = false; j++; continue; }
        if (ch === '/' && !inClass) {
            j++;
            while (j < source.length && /[a-z]/.test(source[j])) j++; // flags
            return j;
        }
        j++;
    }
    return -1;
}

// --- Command line ---

function listFiles(dir) {
    const out = [];
    for (const entry of readdirSync(dir, { withFileTypes: true })) {
        const path = join(dir, entry.name);
        if (entry.isDirectory()) out.push(...listFiles(path));
        else if (/\.(css|js)$/.test(entry.name)) out.push(path);
    }
    return out;
}

export function main(args) {
    if (args[0] === '--check') {
        const dir = args[1];
        const skip = args[2] || '';
        const except = args[3] || '';
        if (!dir || !existsSync(dir)) {
            console.error(`strip-comments: --check needs a folder that exists, not '${dir || ''}'`);
            process.exit(2);
        }
        let found = 0;
        for (const file of listFiles(dir)) {
            if (skip && file.includes(skip) && !(except && file.includes(except))) continue;
            let source = readFileSync(file, 'utf8');
            // The SDK's own version stamp on the published service worker is not a source comment.
            if (file.endsWith('service-worker.js')) source = source.replace(SDK_VERSION_STAMP, '');
            const stripped = file.endsWith('.css') ? stripCss(source) : stripJs(source);
            if (stripped !== source) {
                console.log(`${relative(dir, file)}: still holds a removable comment`);
                found++;
            }
        }
        if (found > 0) {
            console.error(`strip-comments: ${found} file(s) still hold comments`);
            process.exit(1);
        }
        console.log('strip-comments: no comments found');
    } else if (args[0] === '--file') {
        // One file in place: the SDK's dotnet.native.js, which the publish strips after the link
        // (RSipe.Client.csproj). The same strip and parse check as the folder mode.
        const file = args[1];
        if (!file || !existsSync(file)) {
            console.error(`strip-comments: --file needs a file that exists, not '${file || ''}'`);
            process.exit(2);
        }
        const source = readFileSync(file, 'utf8');
        const stripped = file.endsWith('.css') ? stripCss(source) : stripJs(source);
        writeFileSync(file, stripped);
        if (file.endsWith('.js')) {
            const check = spawnSync(process.execPath, ['--check', file], { encoding: 'utf8' });
            if (check.status !== 0) {
                console.error(`strip-comments: ${file} does not parse after stripping:`);
                console.error(check.stderr || check.stdout);
                process.exit(1);
            }
        }
        console.log(`strip-comments: stripped ${file}`);
    } else {
        const [sourceDir, outDir] = args;
        if (!sourceDir || !outDir || !existsSync(sourceDir)) {
            console.error('strip-comments: usage: node strip-comments.mjs <source dir> <output dir> | --file <file> | --check <dir> [skip] [except]');
            process.exit(2);
        }
        const files = listFiles(sourceDir);
        for (const file of files) {
            const rel = relative(sourceDir, file);
            const target = join(outDir, rel);
            const source = readFileSync(file, 'utf8');
            const stripped = file.endsWith('.css') ? stripCss(source) : stripJs(source);
            mkdirSync(dirname(target), { recursive: true });
            writeFileSync(target, stripped);
            if (file.endsWith('.js')) {
                // The publish fails loudly, with the file name, when a stripped file does not parse.
                const check = spawnSync(process.execPath, ['--check', target], { encoding: 'utf8' });
                if (check.status !== 0) {
                    console.error(`strip-comments: ${rel} does not parse after stripping:`);
                    console.error(check.stderr || check.stdout);
                    process.exit(1);
                }
            }
        }
        console.log(`strip-comments: stripped ${files.length} file(s) into ${outDir}`);
    }
}

const invokedDirectly = process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href;
if (invokedDirectly) main(process.argv.slice(2));
