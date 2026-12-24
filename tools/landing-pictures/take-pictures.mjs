// Takes the pictures of the page at / from a local run of the app, in English and Dutch, as WebP, into
// src/RSipe.App/wwwroot/img/landing/. All recipes and names in them are made up. See README.md.
//
//   node take-pictures.mjs
//
// The script does the whole run itself, so a maintenance pass needs one command: it installs its packages when
// they are missing, makes a new database in a temp folder, starts the app on a free port, takes the pictures,
// then stops the app by its PID with its whole process tree and deletes the folder, also after an error. It
// takes no address: it writes only to the app it started itself, never to a server that others use.
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { spawn, spawnSync } from 'node:child_process';

if (process.argv.length > 2) throw new Error('Usage: node take-pictures.mjs. It takes no address: it starts the app itself.');

const repo = path.join(import.meta.dirname, '../..');
const out = path.join(import.meta.dirname, '../../src/RSipe.App/wwwroot/img/landing');
fs.mkdirSync(out, { recursive: true });

// The packages first: the imports below need them.
if (!fs.existsSync(path.join(import.meta.dirname, 'node_modules', 'playwright'))) {
    console.log('Packages are missing: npm ci');
    // Through a shell: current Node refuses to start npm.cmd directly on Windows.
    const installed = spawnSync('npm ci', { cwd: import.meta.dirname, stdio: 'inherit', shell: true });
    if (installed.status !== 0) throw new Error(`npm ci failed.${installed.error ? ' ' + installed.error.message : ''}`);
}
const { chromium } = await import('playwright');
const { launchChrome } = await import('../chrome-profile.mjs');

const size = { width: 390, height: 780 };
// The record and unit separators of the stored shopping list.
const [RS, US] = [30, 31].map(code => String.fromCharCode(code));

// Per language: the member who looks, the cook they share a group with, and the texts. {n} is ingredient n of the recipe, by its name in that language.
const people = { en: { me: 'Robin', other: 'Sam', group: 'Home' }, nl: { me: 'Noor', other: 'Bram', group: 'Thuis' } };
const recipes = [
    {
        key: 'soup', photo: 'noodle-soup', by: 'other', types: 3, minutes: 30, lines: [[300, 'Gram', 'rice noodles'], [250, 'Gram', 'mushrooms'], [400, 'Millilitre', 'coconut milk'], [2, 'Tablespoon', 'vegan red curry paste'], [1, 'Tablespoon', 'fish sauce'], [1, 'Piece', 'lime']],
        en: ['Curry noodle soup', 'A quick weekday soup. The mushrooms fry while the broth heats.', ['Slice the {1} and fry them until brown.', 'Stir in the {3} and the {2}. Let it simmer.', 'Cook the {0} in the soup.', 'Season with the {4} and the juice of the {5}.']],
        nl: ['Currynoedelsoep', 'Een snelle doordeweekse soep. De champignons bakken terwijl de bouillon warm wordt.', ['Snijd de {1} in plakjes en bak ze bruin.', 'Roer de {3} en de {2} erdoor. Laat het zachtjes koken.', 'Kook de {0} in de soep.', 'Maak op smaak met de {4} en het sap van de {5}.']], times: [8, 12, 4, null],
    },
    {
        key: 'basil', photo: 'basil-rice', by: 'me', types: 1, minutes: 25, lines: [[300, 'Gram', 'jasmine rice'], [400, 'Gram', 'pork and beef mince'], [4, 'Piece', 'egg'], [3, 'Tablespoon', 'soy sauce'], [2, 'Piece', 'red chilli']],
        en: ['Basil rice with egg', 'Hot, fast and good with a fried egg on top.', ['Cook the {0}.', 'Fry the {1} with the {4} and the {3}.', 'Fry each {2} and put it on top.']],
        nl: ['Basilicumrijst met ei', 'Pittig, snel en lekker met een gebakken ei erop.', ['Kook de {0}.', 'Bak het {1} met de {4} en de {3}.', 'Bak elk {2} en leg het erop.']], times: [12, 8, 3],
    },
    {
        key: 'tofu', photo: 'tofu-bowl', by: 'other', types: 2, minutes: 25, lines: [[300, 'Gram', 'rice'], [400, 'Gram', 'tofu'], [250, 'Gram', 'mushrooms'], [3, 'Tablespoon', 'soy sauce'], [3, 'Piece', 'spring onion']],
        en: ['Tofu and mushroom rice bowl', 'Everything in one bowl.', ['Cook the {0}.', 'Fry the {1} and the {2}.', 'Add the {3} and the {4}.']],
        nl: ['Rijstkom met tofu en champignons', 'Alles in één kom.', ['Kook de {0}.', 'Bak de {1} en de {2}.', 'Doe de {3} en de {4} erbij.']], times: [12, 10, null],
    },
    {
        key: 'fried', photo: 'fried-rice', by: 'me', types: 1, minutes: 20, lines: [[300, 'Gram', 'rice'], [100, 'Gram', 'salted peanuts'], [2, 'Piece', 'carrot'], [2, 'Tablespoon', 'soy sauce'], [2, 'Piece', 'garlic clove']],
        en: ['Fried rice with peanuts', 'Best with rice of the day before.', ['Cook the {0} and let it cool.', 'Fry each {2} and {4}, then add the {0}.', 'Stir in the {3} and the {1}.']],
        nl: ["Gebakken rijst met pinda's", 'Het lekkerst met rijst van gisteren.', ['Kook de {0} en laat die afkoelen.', 'Bak elke {2} en {4} en doe de {0} erbij.', 'Roer de {3} en de {1} erdoor.']], times: [12, 6, null],
    },
    {
        key: 'lentil', by: 'other', types: 2, minutes: 35, lines: [[250, 'Gram', 'red lentils'], [2, 'Piece', 'onion'], [3, 'Piece', 'carrot'], [1, 'Piece', 'vegetable stock cube']],
        en: ['Lentil soup', 'For a cold day.', ['Fry each {1} and {2}.', 'Add the {0}, water and the {3}. Let it cook.']],
        nl: ['Linzensoep', 'Voor een koude dag.', ['Bak elke {1} en {2}.', 'Doe de {0}, water en het {3} erbij. Laat het koken.']], times: [6, 20],
    },
];

// The address of the app this run started. Set before the pictures are taken; the script takes no address.
let base = '';

// The development run has no login: this cookie names the member who calls.
async function api(user, method, apiPath, body) {
    const response = await fetch(base + apiPath, { method, headers: { Cookie: `rsipe-dev-user=${encodeURIComponent(user)}`, ...(body ? { 'Content-Type': 'application/json' } : {}) }, body: body && JSON.stringify(body) });
    const text = await response.text();
    if (!response.ok) throw new Error(`${method} ${apiPath}: ${response.status} ${text.slice(0, 300)}`);
    return text ? JSON.parse(text) : null;
}

// The photo's two sizes, through the app's own script, so the server accepts them.
async function sendPhoto(page, id, file) {
    const data = `data:image/jpeg;base64,${fs.readFileSync(path.join(import.meta.dirname, 'photos', `${file}.jpg`)).toString('base64')}`;
    const status = await page.evaluate(async ([data, id]) => {
        const { stripMetadata, packBundle, BUNDLE_TYPE } = await import('/app/js/photo.js');
        const image = new Image();
        image.src = data;
        await image.decode();
        const jpeg = async edge => {
            const scale = Math.min(1, edge / Math.max(image.width, image.height));
            const canvas = Object.assign(document.createElement('canvas'), { width: Math.round(image.width * scale), height: Math.round(image.height * scale) });
            canvas.getContext('2d').drawImage(image, 0, 0, canvas.width, canvas.height);
            const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.85));
            return stripMetadata(new Uint8Array(await blob.arrayBuffer()));
        };
        return (await fetch(`/api/v1/recipes/${id}/photos/dish`, { method: 'PUT', headers: { 'Content-Type': BUNDLE_TYPE }, body: packBundle(await jpeg(1600), await jpeg(320)) })).status;
    }, [data, id]);
    if (status !== 200) throw new Error(`Photo ${file}: ${status}`);
}

const contexts = [];
// An error on a page fails the run at the end: its picture may show a broken app.
const pageErrors = [];

async function open(user, language) {
    // As a phone: its scrollbar lies over the page. A PC's takes room at the right (scrollbar-gutter).
    const context = await launchChrome(chromium, { viewport: size, deviceScaleFactor: 2, isMobile: true, hasTouch: true, locale: language === 'nl' ? 'nl-NL' : 'en-GB', timezoneId: 'Europe/Amsterdam', reducedMotion: 'reduce', serviceWorkers: 'block', bypassCSP: true });
    contexts.push(context);
    await context.addCookies([{ name: 'rsipe-dev-user', value: encodeURIComponent(user), url: base }]);
    await context.addInitScript(language => {
        localStorage.setItem('rsipe.language', language);
        localStorage.setItem('rsipe.theme', 'dark');
    }, language);
    const page = await context.newPage();
    // Printed at once too: a run that stops on a missing element never gets to the end.
    page.on('pageerror', error => { console.log(`PAGE ERROR ${error.message}`); pageErrors.push(error.message); });
    return page;
}

const localDay = offset => new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Amsterdam' }).format(new Date(Date.now() + offset * 86400000));

async function take(language) {
    const { me, other, group } = people[language];
    const nameOf = { me, other };
    const catalogue = await api(me, 'GET', '/api/v1/ingredients');
    // The first call with a name makes that member.
    await api(other, 'GET', '/api/v1/me');
    const pages = { me: await open(me, language), other: await open(other, language) };
    for (const page of Object.values(pages)) await page.goto(`${base}/app/`);

    const ids = {};
    for (const recipe of [...recipes].reverse()) {
        const [name, description, steps] = recipe[language];
        const found = recipe.lines.map(([, , english]) => catalogue.find(item => item.nameEn === english) ?? (() => { throw new Error(`Not in the catalogue: ${english}`); })());
        // A step reads with the plural for several pieces. A recipe with "each", "elk" or "elke" before an
        // ingredient in a step uses the singular throughout.
        const singular = /\b(each|elke?) \{/.test(steps.join(' '));
        const label = index => {
            const item = found[index], [amount, unit] = recipe.lines[index];
            const [one, many] = language === 'nl' ? [item.nameNl, item.pluralNl] : [item.nameEn, item.pluralEn];
            return (unit === 'Piece' && amount > 1 && !singular && many) || one;
        };
        const created = await api(nameOf[recipe.by], 'POST', '/api/v1/recipes', {
            name, description, types: recipe.types, yieldAmount: 4, yieldUnit: 'People', readyInMinutes: recipe.minutes, stepLayout: 'OneList', sourceKind: 'Own', sourceName: null, sourceBrand: null, sourceLink: null, version: 0, language,
            ingredients: recipe.lines.map(([amount, unit], index) => ({ amount, unit, ingredientId: found[index].id, newIngredientName: null, newIngredientLanguage: null, section: null, note: null, dontScale: false })),
            steps: steps.map((text, index) => ({ text: text.replace(/\{(\d)\}/g, (_, n) => label(Number(n))), durationMinutes: recipe.times[index], isPrep: false })), variations: [],
        });
        ids[recipe.key] = created.id;
        await api(nameOf[recipe.by], 'POST', `/api/v1/recipes/${created.id}/publish`);
        if (recipe.photo) await sendPhoto(pages[recipe.by], created.id, recipe.photo);
    }
    const home = await api(me, 'POST', '/api/v1/groups', { name: group });
    const otherId = (await api(me, 'GET', '/api/v1/members')).find(member => (member.name ?? member.displayName) === other).id;
    await api(me, 'POST', `/api/v1/groups/${home.id}/members`, { userId: otherId });
    await api(other, 'POST', `/api/v1/groups/${home.id}/members/me/accept`, {});
    await api(me, 'PUT', '/api/v1/me/food-rules', { diet: 'Vegetarian', avoidAllergens: 'None', avoidIngredients: [], dislikeIngredients: [] });
    for (const [key, day] of [['soup', 0], ['fried', 1], ['tofu', 2], ['lentil', 4]])
        await api(me, 'POST', '/api/v1/week/meals', { groupId: home.id, recipeId: ids[key], day: localDay(day), days: 1, people: 4, servings: 4, frozenIngredientIds: [] });

    const page = pages.me;
    await page.evaluate(text => localStorage.setItem('rsipe.shopping', text), ['v1', '', ...['soup', 'tofu', 'lentil'].map(key => `${ids[key]}${US}4`)].join(RS));
    const encoder = await page.context().newPage();
    const shot = async name => {
        await page.waitForLoadState('networkidle');
        // Every photo in view is there, or the script stops: a picture with a grey tile must not pass.
        await page.waitForFunction(() => [...document.images].filter(image => image.getBoundingClientRect().top < innerHeight).every(image => image.complete && image.naturalWidth > 0), null, { timeout: 10000 });
        // Loaded is not yet drawn: with decoding="async" a screenshot can still show an empty frame.
        await page.evaluate(async () => {
            await Promise.all([...document.images].filter(image => image.getBoundingClientRect().top < innerHeight).map(image => image.decode()));
            await new Promise(drawn => requestAnimationFrame(() => requestAnimationFrame(drawn)));
        });
        const png = (await page.screenshot({ animations: 'disabled' })).toString('base64');
        const webp = await encoder.evaluate(async data => {
            const image = new Image();
            image.src = `data:image/png;base64,${data}`;
            await image.decode();
            const canvas = Object.assign(document.createElement('canvas'), { width: 640, height: Math.round(640 * image.height / image.width) });
            const context = canvas.getContext('2d');
            context.imageSmoothingQuality = 'high';
            context.drawImage(image, 0, 0, canvas.width, canvas.height);
            return canvas.toDataURL('image/webp', 0.75).split(',')[1];
        }, png);
        const file = path.join(out, `${name}.${language}.webp`);
        fs.writeFileSync(file, Buffer.from(webp, 'base64'));
        console.log(path.basename(file), (fs.statSync(file).size / 1024).toFixed(1), 'KiB');
    };
    const visit = async (address, ready) => { await page.goto(`${base}/app/${address}`); await page.locator(ready).first().waitFor(); };

    // Puts the element just under the page's top row, which stays in view.
    const scrollTo = (selector, index = 0, under = 72) => page.locator(selector).nth(index).evaluate((element, under) => window.scrollTo(0, element.getBoundingClientRect().top + window.scrollY - under), under);

    // The two tall pictures at the top of the page.
    await visit('', '.recipe-card');
    await page.locator('.recipe-card-photo').nth(recipes.filter(recipe => recipe.photo).length - 1).waitFor();
    await shot('home');
    // The same screen once more in light, to show next to the dark one. app.js sets this attribute from the
    // stored theme, so the next page load is dark again.
    await page.evaluate(() => { document.documentElement.dataset.theme = 'light'; });
    await shot('home-light');
    // Not the small blurred copy that shows first.
    await visit(`recipes/${ids.soup}`, '.recipe-photo:not(.recipe-photo-blur)');
    await shot('recipe');

    // The six feature pictures: a lower window, so each shows only what it is about.
    await page.setViewportSize({ width: size.width, height: 560 });
    await visit(`recipes/${ids.soup}`, '.food-block');
    await scrollTo('.food-block');
    await shot('rules');
    for (let press = 0; press < 2; press++) await page.locator('.stepper .round-button').last().click();
    await scrollTo('.stepper', 0, 118);
    await shot('amounts');
    await visit('week', '.day-row');
    await scrollTo('.app-main h2');
    await shot('week');
    await visit('shopping', '.shopping-line');
    // "To buy" goes under the title row, so the third shop section and its first line are above the bottom bar.
    await scrollTo('.shopping-section', 0, 68);
    await shot('shopping');
    await visit('recipes/import', '.app-main h1');
    // The Photo tab by its id, not as the last chip: the order of the tabs can change.
    await page.locator('#tab-photo').click();
    await shot('import');
    // Last: the running timer shows on every page after it.
    await visit(`recipes/${ids.soup}/cook`, '.cook');
    // Ingredients, step 1, step 2.
    for (const amount of [/250\sg/, /400\sml/]) {
        await page.locator('.cook-nav .button').last().click();
        await page.locator('.cook-step-text', { hasText: amount }).waitFor({ timeout: 5000 });
    }
    await page.locator('.cook .timer-main').first().click({ timeout: 5000 });
    await shot('cook');
}

// --- The run: a new database in a temp folder, the app on a free port, then the pictures. ---

const scratch = fs.mkdtempSync(path.join(os.tmpdir(), 'rsipe-pictures-'));
// The database and the offers folder live in the temp folder, so both go with it.
const env = { ...process.env, ConnectionStrings__RSipe: `Data Source=${path.join(scratch, 'rsipe.db')}`, Offers__Folder: path.join(scratch, 'offers'), ASPNETCORE_ENVIRONMENT: 'Development' };

function run(command, args) {
    const result = spawnSync(command, args, { cwd: repo, env, stdio: 'inherit' });
    if (result.status !== 0) throw new Error(`${command} ${args.join(' ')} failed.`);
}

function freePort() {
    return new Promise((resolve, reject) => {
        const server = net.createServer();
        server.on('error', reject);
        server.listen(0, '127.0.0.1', () => {
            const { port } = server.address();
            server.close(() => resolve(port));
        });
    });
}

let appLog = '';

async function waitForApp(app) {
    const deadline = Date.now() + 10 * 60 * 1000;
    while (Date.now() < deadline) {
        if (app.exitCode !== null) throw new Error(`The app stopped during its start (exit ${app.exitCode}):\n${appLog}`);
        try {
            const response = await fetch(`${base}/api/v1/health`);
            if (response.ok) return;
        } catch {
            // Not up yet.
        }
        await new Promise(resolve => setTimeout(resolve, 1000));
    }
    throw new Error(`The app did not answer on ${base} within 10 minutes:\n${appLog}`);
}

// Stops the app by its PID, with its whole process tree: `dotnet run` starts the app as its own child.
function stopApp(app) {
    if (app.pid === undefined) return;
    if (process.platform === 'win32') {
        spawnSync('taskkill', ['/PID', String(app.pid), '/T', '/F'], { stdio: 'ignore' });
    } else {
        // detached: true makes the app the head of its own process group, so the group goes with one signal.
        try {
            process.kill(-app.pid, 'SIGTERM');
        } catch {
            // Already gone.
        }
    }
}

let app = null;
try {
    run('dotnet', ['tool', 'restore']);
    run('dotnet', ['ef', 'database', 'update', '--project', 'src/RSipe.DAL', '--startup-project', 'src/RSipe.App']);
    const port = await freePort();
    base = `http://127.0.0.1:${port}`;
    console.log(`Starting the app on ${base}, with a new database in ${scratch}`);
    app = spawn('dotnet', ['run', '--project', 'src/RSipe.App', '-c', 'Release', '--no-launch-profile', '--urls', base], { cwd: repo, env, stdio: ['ignore', 'pipe', 'pipe'], detached: process.platform !== 'win32' });
    app.stdout.on('data', data => { appLog = (appLog + data).slice(-4000); });
    app.stderr.on('data', data => { appLog = (appLog + data).slice(-4000); });
    await waitForApp(app);
    await Promise.all(['en', 'nl'].map(take));
} finally {
    // Also after an error: no app and no temp folder left behind.
    if (app) stopApp(app);
    await Promise.all(contexts.map(context => context.close()));
    fs.rmSync(scratch, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
if (pageErrors.length) throw new Error(`Errors on the app's pages, do not use these pictures: ${pageErrors.join('; ')}`);
console.log('--- end');
