// Joins the screen stylesheets of the client's wwwroot into one file at publish time, so the
// first download of /app fetches one CSS file instead of fourteen (docs/features/download-size.md).
// The source files stay split; only the publish joins them, after strip-comments.mjs has stripped
// their comments. The joined file takes the address of the first stylesheet index.html links
// (css/app.css), and the published index.html links only that file and the print stylesheet,
// whose media attribute keeps it out of the join. A stylesheet with @import or @charset fails the
// publish: those only work at the start of a file.
//
//   node join-stylesheets.mjs <wwwroot> <strip folder>
//
// No packages: Node's own modules only.

import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const JOINED = 'css/app.css';
// A screen stylesheet link: rel="stylesheet", an href under css/, and no other attribute (the
// print stylesheet's media="print" keeps it out).
const LINK = /^[ \t]*<link rel="stylesheet" href="(css\/[^"]+\.css)">\r?\n/gm;
// The stylesheet links of the published page: the joined file and the print stylesheet.
const KEPT = [`<link rel="stylesheet" href="${JOINED}">`, '<link rel="stylesheet" href="css/print.css" media="print">'];

export function joinStylesheets(html, read) {
    const links = [...html.matchAll(LINK)];
    const names = links.map(match => match[1]);
    if (names.length < 2 || names[0] !== JOINED) {
        throw new Error(`index.html must link ${JOINED} first and at least one more screen stylesheet, but links: ${names.join(', ') || 'none'}`);
    }
    const css = names.map(name => {
        const text = read(name);
        if (/@(import|charset)\b/.test(text)) throw new Error(`${name} holds @import or @charset, which only works at the start of a file`);
        return text;
    }).join('\n');
    // Keep the first link (the joined file takes its address), drop the rest.
    let first = true;
    const joinedHtml = html.replace(LINK, link => (first ? ((first = false), link) : ''));
    // A screen stylesheet link written any other way stays linked after the join and changes the
    // cascade order: fail instead of shipping that. So the page may say stylesheet in two link
    // tags only, exactly as KEPT has them. A tag is read up to the next "<", so a ">" in an
    // attribute value does not end it early.
    const leftover = [...joinedHtml.matchAll(/<link\b[^<]*/gi)]
        .map(match => match[0].trim())
        .filter(tag => /stylesheet/i.test(tag) && !KEPT.includes(tag));
    if (leftover.length > 0) {
        throw new Error(`index.html still links a screen stylesheet the join did not take: ${leftover.join('; ')}`);
    }
    return { css, html: joinedHtml, joined: names.slice(1) };
}

function main(args) {
    const [wwwroot, stripDir] = args;
    if (!wwwroot || !stripDir) {
        console.error('join-stylesheets: usage: node join-stylesheets.mjs <wwwroot> <strip folder>');
        process.exit(2);
    }
    try {
        const result = joinStylesheets(
            fs.readFileSync(path.join(wwwroot, 'index.html'), 'utf8'),
            name => fs.readFileSync(path.join(stripDir, name), 'utf8'));
        fs.writeFileSync(path.join(stripDir, JOINED), result.css);
        fs.writeFileSync(path.join(stripDir, 'index.html'), result.html);
        for (const name of result.joined) fs.rmSync(path.join(stripDir, name));
        console.log(`join-stylesheets: joined ${result.joined.length + 1} stylesheets into ${JOINED}`);
    } catch (error) {
        console.error(`join-stylesheets: ${error.message}`);
        process.exit(1);
    }
}

const invokedDirectly = process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href;
if (invokedDirectly) main(process.argv.slice(2));
