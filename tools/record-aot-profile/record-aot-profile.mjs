// Records which .NET methods run when the RSipe app starts, into
// src/RSipe.Client/AotProfile/startup.aotprofile. Publish then compiles those methods ahead of time
// (partial AOT; see RSipe.Client.csproj).
//
// Run it after bigger code changes and after a .NET update. Before you commit the new list, publish
// and run .github/scripts/check-download-size.sh: a list that grows the first download over its
// budget needs a budget decision first (docs/fast-start.md, "partial AOT"):
//   cd tools/record-aot-profile
//   npm ci
//   node record-aot-profile.mjs
//
// Needs git, Node, the .NET SDK with the wasm-tools workload, and Google Chrome. It copies the repo
// to a temporary folder and publishes a build with .NET's AOT profiler there (-p:RecordAotProfile=true):
// in the repo's own obj folder, files left by an AOT publish break that build ("NIY encountered").
// Then it starts the build and opens the app in Chrome with a Dutch browser language: once to fill
// the cache, and again for the start the list is about, a start from the cache. It answers the health
// check, who is signed in and the recipe list itself, with 30 synthetic recipes, so the start takes a
// signed-in member's path. It saves the list once that start has drawn the cached recipes, shown the
// fresh ones and handled the health and member answers, and after a tap on a recipe card has drawn
// the recipe page.
//
// Before it saves, it publishes the copy with the new list as a normal build and opens a recipe page
// in it: a list that crashes that page (docs/fast-start.md) is not saved. To run only that check on a
// list file: node record-aot-profile.mjs --check <list file>
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { launchChrome } from '../chrome-profile.mjs';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const output = path.join(repoRoot, 'src', 'RSipe.Client', 'AotProfile', 'startup.aotprofile');
// With --check <list file>, it records nothing: it only checks that the recipe page renders with that list.
const checkFile = process.argv[2] === '--check' ? path.resolve(process.argv[3] ?? '') : null;
if (checkFile && !(fs.existsSync(checkFile) && fs.statSync(checkFile).isFile())) {
    console.error(`record-aot-profile: usage: node record-aot-profile.mjs --check <list file> (${process.argv[3] ? `${checkFile} is not a file` : 'no file given'})`);
    process.exit(1);
}
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'rsipe-aot-profile-'));
const copy = path.join(work, 'repo');
const publishFolder = path.join(work, 'publish');
const appLog = path.join(work, 'app.log');

// The browser calls into .NET for a timer and a thread pool job through code that is compiled ahead
// of time in any case, and that code calls these methods directly. A list without them crashes the
// app at its first timer or thread pool job ("null function").
const requiredMethods = ['TimerHandler', 'BackgroundJobHandler'];

class RecordingError extends Error { }

function fail(message) {
    throw new RecordingError(message);
}

function freePort() {
    return new Promise((resolve, reject) => {
        const server = net.createServer().once('error', reject).listen(0, '127.0.0.1', () => {
            const { port } = server.address();
            server.close(() => resolve(port));
        });
    });
}

function copyRepo() {
    // Tracked files, and new files that .gitignore does not exclude: no bin, obj or node_modules.
    const files = spawnSync('git', ['-C', repoRoot, 'ls-files', '-z', '-co', '--exclude-standard'], { encoding: 'utf8' });
    if (files.status !== 0) {
        fail(`git ls-files failed: ${files.stderr}`);
    }
    for (const file of files.stdout.split('\0').filter(Boolean)) {
        if (fs.existsSync(path.join(repoRoot, file))) {
            fs.cpSync(path.join(repoRoot, file), path.join(copy, file));
        }
    }
}

// A process that ends by a signal, such as .NET aborting on an error at start, keeps exitCode null.
const ended = app => app.exitCode !== null || app.signalCode !== null;

// Windows keeps the files of a running process locked, so wait for it to end.
async function stopApp(app) {
    if (ended(app)) {
        return;
    }
    const exited = new Promise(resolve => app.once('exit', resolve));
    app.kill();
    await exited;
}

async function startApp(folder) {
    const origin = `http://127.0.0.1:${await freePort()}`;
    const log = fs.openSync(appLog, 'a');
    const app = spawn('dotnet', ['RSipe.App.dll'], {
        cwd: folder,
        stdio: ['ignore', log, log],
        env: {
            ...process.env,
            ASPNETCORE_URLS: origin,
            ASPNETCORE_ENVIRONMENT: 'Production',
            // Production switches the login on, which needs mail settings. These runs have none,
            // so they switch it off.
            Login__Enabled: 'false',
            // Production also fetches the offers at a start; these short runs must not call the source.
            Offers__FetchAtStart: 'false',
            // The app needs a database setting to start. The page answers the health check itself,
            // so the database is never opened.
            ConnectionStrings__RSipe: `Data Source=${path.join(work, 'unused.db')}`,
        },
    });
    fs.closeSync(log);
    for (let attempt = 0; attempt < 80; attempt++) {
        if (ended(app)) {
            fail(`the app stopped (${app.exitCode ?? app.signalCode}):\n${fs.readFileSync(appLog, 'utf8')}`);
        }
        if (await fetch(`${origin}/app/`).then(response => response.ok, () => false)) {
            return { app, origin };
        }
        await new Promise(resolve => setTimeout(resolve, 250));
    }
    await stopApp(app);
    fail(`the app did not answer on ${origin} within 20 s:\n${fs.readFileSync(appLog, 'utf8')}`);
}

// Waits on the page, and on a timeout says what the browser console showed.
async function waitFor(page, problems, what, condition, argument = null) {
    try {
        await page.waitForFunction(condition, argument, { timeout: 30000 });
    } catch {
        fail(`waited 30 s for ${what}. Browser console:\n${problems.join('\n') || '(nothing)'}`);
    }
}

// The signed-in member that GET /api/v1/me answers (see newPage). The stored account value is built
// from the same values (AccountStore.SignedIn: "in", role, id and name on separate lines), so the
// wait below and the answer cannot drift apart.
const member = { id: 1, name: 'Test cook', email: 'cook@example.com', role: 'Member' };
const storedAccount = `in\n${member.role}\n${member.id}\n${member.name}`;

async function startOnce(page, problems, origin, how) {
    if (how === 'first visit') {
        await page.goto(`${origin}/app/`);
    } else {
        await page.reload();
    }
    await waitFor(page, problems, `the first screen (${how})`, () => document.documentElement.dataset.startTime);
    // The start screen marks the list fresh once the API answered.
    await waitFor(page, problems, `the fresh recipe list (${how})`,
        () => document.querySelector('.recipes[data-list-state="fresh"] .recipe-card'));
    // The app keeps the API version once the health check answered.
    await waitFor(page, problems, `the health answer (${how})`, () => localStorage.getItem('rsipe.apiVersion') === '0.0.0');
    // The app keeps the member's role, id and name once /api/v1/me answered.
    await waitFor(page, problems, `the member answer (${how})`, stored => localStorage.getItem('rsipe.account') === stored, storedAccount);
}

// What a signed-in member's list could hold: 30 published recipes and drafts.
const recipes = Array.from({ length: 30 }, (_, index) => ({
    id: 30 - index,
    name: `Recept ${30 - index}`,
    types: index % 3 === 0 ? 'Dinner, Lunch' : 'Dinner',
    readyInMinutes: 20 + index,
    authorName: 'Test cook',
    isDraft: index % 5 === 0,
    isMine: index % 5 === 0,
}));

// A recipe with ingredients and steps, as GET /api/v1/recipes/{id} answers it (RecipeDetails; enums
// as numbers). The recipe page runs the code for amounts, servings and steps: code that a start on
// the list never reaches.
const recipeDetails = id => ({
    id, name: `Recept ${id}`, description: 'Synthetic recipe', types: 1, yieldAmount: 4, yieldUnit: 0, readyInMinutes: 30,
    stepLayout: 0, sourceKind: 0, sourceName: null, sourceBrand: null, sourceLink: null, isDraft: false, isMine: true,
    authorName: 'Test cook', version: 1,
    ingredients: [
        { amount: 600, unit: 1, ingredient: { id: 1, nameNl: 'kipdij', pluralNl: null, nameEn: 'chicken thigh', pluralEn: null }, section: null, note: null, dontScale: false },
        { amount: 3, unit: 5, ingredient: { id: 2, nameNl: 'ketjap manis', pluralNl: null, nameEn: 'ketjap manis', pluralEn: null }, section: null, note: null, dontScale: false },
    ],
    steps: [
        { text: 'Snijd de kip en bak hem 10 minuten.', durationMinutes: 10, isPrep: false },
        { text: 'Serveer met rijst.', durationMinutes: null, isPrep: false },
    ],
    variations: [], contributedVariations: [], dishPhoto: null, boxPhoto: null, isPinned: false, language: 'nl', translated: null,
});

// A page whose API answers are stubbed: a healthy API and a signed-in member, so each start takes
// the usual path (the answers shown and cached). The app runs as Production with the login off
// (see startApp). Returns the page and the list its console errors go to.
async function newPage(chrome) {
    const page = await chrome.newPage();
    const problems = [];
    page.on('console', message => message.type() === 'error' && problems.push(message.text()));
    page.on('pageerror', error => problems.push(error.message));
    await page.route('**/api/v1/health', route => route.fulfill({ json: { status: 'ok', version: '0.0.0' } }));
    await page.route('**/api/v1/me', route => route.fulfill({ json: member }));
    // The member's food rules as GET /api/v1/me/checked-food-rules answers them (CheckedFoodRules, enums as
    // numbers): no diet, no rules and no group part. Without a stub the app's own server answers 401.
    await page.route('**/api/v1/me/checked-food-rules*', route => route.fulfill({
        json: { mine: { diet: null, avoidAllergens: 0, avoidIngredients: [], dislikeIngredients: [], shareWithGroups: true }, group: null },
    }));
    // By path: the start screen asks for `?by=home`.
    await page.route(url => url.pathname === '/api/v1/recipes', route => route.fulfill({ json: recipes }));
    await page.route(url => /^\/api\/v1\/recipes\/\d+$/.test(url.pathname), route =>
        route.fulfill({ json: recipeDetails(Number(new URL(route.request().url()).pathname.split('/').pop())) }));
    // The start screen asks for the member's import jobs after its first render: no jobs.
    await page.route(url => url.pathname === '/api/v1/import/jobs', route => route.fulfill({ json: [] }));
    return { page, problems };
}

// The check on a new list: publishes the copy with it, as a normal build (partial AOT), and opens a
// recipe page in Chrome, by a tap on a card and by a load of its address. A list that leaves out
// something the recipe page needs crashes it with a Mono assertion (docs/fast-start.md), so the
// list is not saved then. Returns when the page renders, otherwise fails.
async function checkRecipePage(list) {
    fs.writeFileSync(path.join(copy, 'src', 'RSipe.Client', 'AotProfile', 'startup.aotprofile'), list);
    // A publish on top of the recording's files breaks ("NIY encountered"): start from a clean source tree.
    for (const project of fs.readdirSync(path.join(copy, 'src'))) {
        for (const folder of ['bin', 'obj']) {
            fs.rmSync(path.join(copy, 'src', project, folder), { recursive: true, force: true });
        }
    }
    const checkFolder = path.join(work, 'check');
    console.log('Publishing a build with the new list, to check the recipe page…');
    const publish = spawnSync('dotnet', ['publish', path.join(copy, 'src', 'RSipe.App'), '-c', 'Release',
        '-o', checkFolder, '-nologo', '-v', 'q'], { stdio: 'inherit' });
    if (publish.status !== 0) {
        fail('dotnet publish with the new list failed (see above).');
    }
    const started = await startApp(checkFolder);
    try {
        const { page, problems } = await newPage(browser);
        try {
            await startOnce(page, problems, started.origin, 'first visit');
            await page.click('.recipe-card');
            await waitFor(page, problems, 'the recipe page (tap on a card)', () => document.querySelector('.recipe-head h1'));
            await page.goto(`${started.origin}/app/recipes/2`);
            await waitFor(page, problems, 'the recipe page (its address)', () => document.querySelector('.recipe-head h1')?.textContent === 'Recept 2');
        } catch (error) {
            if (!(error instanceof RecordingError)) {
                throw error;
            }
            fail(`the recipe page does not render with this list, so it is not saved (docs/fast-start.md, "partial AOT"). ${error.message}`);
        } finally {
            await page.close();
        }
    } finally {
        await stopApp(started.app);
    }
}

let app;
let browser;

async function openChrome() {
    try {
        browser = await launchChrome(chromium, { locale: 'nl-NL' });
    } catch (error) {
        fail(`could not start Google Chrome: install it, then run this again. (${error.message.split('\n')[0]})`);
    }
}

async function record() {
    console.log('Publishing a build with the AOT profiler…');
    const publish = spawnSync('dotnet', ['publish', path.join(copy, 'src', 'RSipe.App'), '-c', 'Release',
        '-p:RecordAotProfile=true', '-o', publishFolder, '-nologo', '-v', 'q'], { stdio: 'inherit' });
    if (publish.status !== 0) {
        fail('dotnet publish failed: the error above says why. For NETSDK1147 (the wasm-tools workload is missing), run: dotnet workload install wasm-tools --version "$(dotnet --version)"');
    }

    const started = await startApp(publishFolder);
    app = started.app;

    await openChrome();
    const { page, problems } = await newPage(browser);

    await startOnce(page, problems, started.origin, 'first visit');
    // The worker takes over the page from the next load on.
    await waitFor(page, problems, 'the service worker', async () => (await navigator.serviceWorker.ready).active?.state === 'activated');
    await startOnce(page, problems, started.origin, 'start from the cache');
    if (!await page.evaluate(() => navigator.serviceWorker.controller !== null)) {
        fail('the second start did not come from the service worker.');
    }

    // Then a recipe page, by a tap on a card (a new page load would start the runtime again and lose
    // the recording). A list without the recipe page's methods crashes it, see docs/fast-start.md.
    await page.click('.recipe-card');
    await waitFor(page, problems, 'the recipe page', () => document.querySelector('.recipe-head h1'));

    // An API call the stubs in newPage miss answers 401 from the app's own server (the login is off, so
    // no member is signed in there): the recorded start then takes a path no real start takes.
    if (problems.length > 0) {
        fail(`the browser console showed ${problems.length} error(s) during the recording, so the list is not saved; a call may need a stub in newPage:\n${problems.join('\n')}`);
    }

    console.log('The browser console showed no errors during the recording.');

    const bytes = await page.evaluate(async () => {
        const runtime = globalThis.getDotnetRuntime(0);
        const exports = await runtime.getAssemblyExports('RSipe.Client.dll');
        await exports.RSipe.Client.AotProfile.AotProfileRecorder.StopAsync();
        const data = runtime.INTERNAL.aotProfileData;
        return data ? Array.from(data) : null;
    });
    if (!bytes || bytes.length === 0) {
        fail(`the AOT profiler handed over no data. Browser console:\n${problems.join('\n') || '(nothing)'}`);
    }
    const list = Buffer.from(bytes);
    const missing = requiredMethods.filter(name => !list.includes(name));
    if (missing.length > 0) {
        fail(`the list lacks ${missing.join(' and ')}; the app would crash at its first timer or thread pool job. Check AotProfileRecorder.StopAsync.`);
    }

    await checkRecipePage(list);

    fs.writeFileSync(output, list);
    console.log(`Saved ${(list.length / 1024).toFixed(0)} KiB to ${path.relative(repoRoot, output)}. Run the publish and the size check before you commit it.`);
}

try {
    copyRepo();
    if (checkFile) {
        await openChrome();
        await checkRecipePage(fs.readFileSync(checkFile));
        console.log(`The recipe page renders with ${checkFile}.`);
    } else {
        await record();
    }
} catch (error) {
    console.error(`record-aot-profile: ${error instanceof RecordingError ? error.message : error.stack}`);
    process.exitCode = 1;
} finally {
    await browser?.close().catch(error => console.warn(`record-aot-profile: closing Chrome failed: ${error.message}`));
    if (app) {
        await stopApp(app);
    }
    fs.rmSync(work, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
