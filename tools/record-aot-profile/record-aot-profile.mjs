// Records which .NET methods run when the RSipe app starts, into
// src/RSipe.Client/AotProfile/startup.aotprofile. Publish then compiles those methods ahead of time
// (partial AOT; see RSipe.Client.csproj).
//
// Run it after bigger code changes and after a .NET update, then commit the new list:
//   cd tools/record-aot-profile
//   npm ci
//   node record-aot-profile.mjs
//
// Needs git, the .NET SDK with the wasm-tools workload, and Google Chrome. It copies the repo to a
// temporary folder and publishes a build with .NET's AOT profiler there (-p:RecordAotProfile=true):
// in the repo's own obj folder, files left by an AOT publish break that build ("NIY encountered").
// Then it starts the build and opens the app in Chrome with a Dutch browser language: once to fill
// the cache, and again for the start the list is about, a start from the cache. It answers the health
// check, who is signed in and the recipe list itself, with 30 synthetic recipes, so the start takes a
// signed-in member's path. It saves the list once that start has drawn the cached recipes, shown the
// fresh ones and handled the health and member answers.
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const output = path.join(repoRoot, 'src', 'RSipe.Client', 'AotProfile', 'startup.aotprofile');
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

async function startApp() {
    const origin = `http://127.0.0.1:${await freePort()}`;
    const log = fs.openSync(appLog, 'a');
    const app = spawn('dotnet', ['RSipe.App.dll'], {
        cwd: publishFolder,
        stdio: ['ignore', log, log],
        env: {
            ...process.env,
            ASPNETCORE_URLS: origin,
            ASPNETCORE_ENVIRONMENT: 'Production',
            // Production switches the login on, which needs mail settings. These runs have none,
            // so they switch it off.
            Login__Enabled: 'false',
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
    fail(`the app did not answer on ${origin} within 20 s:\n${fs.readFileSync(appLog, 'utf8')}`);
}

// Waits on the page, and on a timeout says what the browser console showed.
async function waitFor(page, problems, what, condition) {
    try {
        await page.waitForFunction(condition, null, { timeout: 30000 });
    } catch {
        fail(`waited 30 s for ${what}. Browser console:\n${problems.join('\n') || '(nothing)'}`);
    }
}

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
    // The app keeps the member's role and name once /api/v1/me answered.
    await waitFor(page, problems, `the member answer (${how})`, () => localStorage.getItem('rsipe.account') === 'in\nMember\nTest cook');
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

let app;
let browser;
try {
    copyRepo();

    console.log('Publishing a build with the AOT profiler…');
    const publish = spawnSync('dotnet', ['publish', path.join(copy, 'src', 'RSipe.App'), '-c', 'Release',
        '-p:RecordAotProfile=true', '-o', publishFolder, '-nologo', '-v', 'q'], { stdio: 'inherit' });
    if (publish.status !== 0) {
        fail('dotnet publish failed (see above). It needs the wasm-tools workload: dotnet workload install wasm-tools');
    }

    const started = await startApp();
    app = started.app;

    try {
        browser = await chromium.launch({ channel: 'chrome' });
    } catch (error) {
        fail(`could not start Google Chrome: install it, then run this again. (${error.message.split('\n')[0]})`);
    }
    const page = await browser.newPage({ locale: 'nl-NL' });
    const problems = [];
    page.on('console', message => message.type() === 'error' && problems.push(message.text()));
    page.on('pageerror', error => problems.push(error.message));
    // A healthy API and a signed-in member, so each start takes the usual path: the answers shown
    // and cached. The app runs as Production with the login off (see startApp).
    await page.route('**/api/v1/health', route => route.fulfill({ json: { status: 'ok', version: '0.0.0' } }));
    await page.route('**/api/v1/me', route => route.fulfill({ json: { id: 1, name: 'Test cook', email: 'cook@example.com', role: 'Member' } }));
    // By path: the start screen asks for `?by=home`.
    await page.route(url => url.pathname === '/api/v1/recipes', route => route.fulfill({ json: recipes }));

    await startOnce(page, problems, started.origin, 'first visit');
    // The worker takes over the page from the next load on.
    await waitFor(page, problems, 'the service worker', async () => (await navigator.serviceWorker.ready).active?.state === 'activated');
    await startOnce(page, problems, started.origin, 'start from the cache');
    if (!await page.evaluate(() => navigator.serviceWorker.controller !== null)) {
        fail('the second start did not come from the service worker.');
    }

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

    fs.writeFileSync(output, list);
    console.log(`Saved ${(list.length / 1024).toFixed(0)} KiB to ${path.relative(repoRoot, output)}. Commit it.`);
} catch (error) {
    console.error(`record-aot-profile: ${error instanceof RecordingError ? error.message : error.stack}`);
    process.exitCode = 1;
} finally {
    await browser?.close().catch(error => console.warn(`record-aot-profile: closing Chrome failed: ${error.message}`));
    if (app && !ended(app)) {
        // Windows keeps the files of a running process locked, so wait for it to end.
        const exited = new Promise(resolve => app.once('exit', resolve));
        app.kill();
        await exited;
    }
    fs.rmSync(work, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
