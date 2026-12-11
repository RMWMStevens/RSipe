// Compares the cached start of two RSipe builds in Google Chrome, and fails when the second build is
// more than 10% slower than the first. .github/workflows/start-time.yml runs it on a PR, with the
// base as A and the PR as B. It also runs on a PC with Google Chrome:
//   cd tools/measure-start
//   npm ci
//   node compare-start.mjs <publish folder A> <publish folder B> --db <SQLite file> [--starts 5]
//
// Each publish folder is the output of .github/scripts/publish-app.sh, with RUNTIME_ID set to the
// runtime of the machine that measures: linux-x64 on the runner, win-x64 on a Windows PC. The
// SQLite file must hold every migration of both builds: the health check answers 503 otherwise, and
// this script stops.
//
// It measures in the order A B B A, so a machine that gets slower during the runs slows both builds
// alike. Each run starts the build, opens a new Chrome profile, installs the app with one visit, does
// warm-up starts, then the counted starts from the cache (--starts, default 5), each in a new tab
// with a 4x CPU slowdown. The number is the app's own start time (<html data-start-time>, or
// #start-time on an older build): from navigation start to the first render.
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { chromium } from 'playwright';
import { MeasureError, median, verdict } from './verdict.mjs';

const MAX_SLOWER_PERCENT = 10;
const CPU_SLOWDOWN = 4;
// Time on the page after each start, so Chrome can write its code cache, and the pause before the
// next start.
const DWELL_MS = 3000;
const PAUSE_MS = 1500;
const WAIT_MS = 60000;
// In all five CI runs where both builds were the same (7 Dec 2026), the first run of the job had one
// or two slow starts. The first run is always A, so it gets extra warm-up starts.
const WARM_UP_STARTS_FIRST_RUN = 3;
const WARM_UP_STARTS = 1;

function fail(message) {
    throw new MeasureError(message);
}

function parseOptions(args) {
    const [folderA, folderB, ...rest] = args;
    const option = (name, fallback) => {
        const index = rest.indexOf(`--${name}`);
        return index >= 0 ? rest[index + 1] : fallback;
    };
    const options = { folderA, folderB, db: option('db'), starts: Number(option('starts', 5)) };
    if (!folderA || !folderB || !options.db) {
        fail('usage: node compare-start.mjs <publish folder A> <publish folder B> --db <SQLite file> [--starts 5]');
    }
    for (const folder of [folderA, folderB]) {
        if (!fs.existsSync(path.join(folder, 'RSipe.App.dll'))) {
            fail(`${folder} holds no RSipe.App.dll: give the output folder of .github/scripts/publish-app.sh`);
        }
    }
    if (!fs.existsSync(options.db)) {
        fail(`the SQLite file ${options.db} does not exist: run the migration bundle against it first`);
    }
    if (!Number.isInteger(options.starts) || options.starts < 1) {
        fail('--starts must be a whole number of 1 or more');
    }
    return options;
}

function freePort() {
    return new Promise((resolve, reject) => {
        const server = net.createServer().once('error', reject).listen(0, '127.0.0.1', () => {
            const { port } = server.address();
            server.close(() => resolve(port));
        });
    });
}

const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

// A process that ends by a signal, such as .NET aborting on an error at start, keeps exitCode null.
const ended = app => app.exitCode !== null || app.signalCode !== null;

async function startApp(publishFolder, db, appLog) {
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
            ConnectionStrings__RSipe: `Data Source=${path.resolve(db)}`,
        },
    });
    fs.closeSync(log);
    let spawnError;
    app.once('error', error => { spawnError = error; });
    // Settles on 'exit', or on 'error' when dotnet could not start at all.
    const exited = once(app, 'exit').catch(() => { });
    const running = { app, exited, origin };
    let status = 'no answer';
    for (let attempt = 0; attempt < 80; attempt++) {
        if (spawnError) {
            fail(`could not start dotnet (${spawnError.message}): install the ASP.NET Core 10 runtime, then run this again`);
        }
        if (ended(app)) {
            fail(`the app in ${publishFolder} stopped (${app.exitCode ?? app.signalCode}):\n${fs.readFileSync(appLog, 'utf8')}`);
        }
        status = await fetch(`${origin}/api/v1/health`).then(response => response.status, () => 'no answer');
        if (status === 200) {
            return running;
        }
        await sleep(250);
    }
    await stopApp(running);
    const hint = status === 503 ? ' A 503 means the SQLite file misses a migration of this build.' : '';
    fail(`the health check of ${publishFolder} gave ${status} for 20 s.${hint}\n${fs.readFileSync(appLog, 'utf8')}`);
}

async function stopApp({ app, exited }) {
    if (!ended(app)) {
        app.kill();
    }
    // Windows keeps the files of a running process locked, so wait for it to end.
    await exited;
}

// Runs in each page before its own scripts: keeps the time of the latest largest contentful paint.
function observeLargestPaint() {
    new PerformanceObserver(list => {
        const last = list.getEntries().at(-1);
        if (last) {
            window.__rsipeLargestPaint = Math.round(last.startTime);
        }
    }).observe({ type: 'largest-contentful-paint', buffered: true });
}

function collectProblems(page) {
    const problems = [];
    page.on('console', message => message.type() === 'error' && problems.push(message.text()));
    page.on('pageerror', error => problems.push(error.message));
    return problems;
}

// Waits on the page, and on a timeout says what the browser console showed.
async function waitFor(page, problems, what, condition) {
    try {
        await page.waitForFunction(condition, null, { timeout: WAIT_MS });
    } catch {
        fail(`waited ${WAIT_MS / 1000} s for ${what}. Browser console:\n${problems.join('\n') || '(nothing)'}`);
    }
}

// Runs in the page: this start's time in ms, or null before the first render. A build sets
// <html data-start-time> at its first render; an older build, such as the base of a PR, shows
// "{n} ms" in #start-time on its home page instead.
function readStartTime() {
    const marked = document.documentElement.dataset.startTime;
    if (marked) {
        return Number(marked);
    }
    const shown = /(\d+) ms/.exec(document.querySelector('#start-time')?.textContent ?? '');
    return shown ? Number(shown[1]) : null;
}

async function openStart(context, origin, what) {
    const page = await context.newPage();
    const problems = collectProblems(page);
    const cdp = await context.newCDPSession(page);
    await cdp.send('Emulation.setCPUThrottlingRate', { rate: CPU_SLOWDOWN });
    await page.goto(`${origin}/app/`);
    await waitFor(page, problems, `the first screen (${what})`, readStartTime);
    // The largest paint can come just after the first render.
    await page.waitForTimeout(300);
    const result = await page.evaluate(() => ({
        largestPaint: window.__rsipeLargestPaint ?? null,
        fromWorker: navigator.serviceWorker.controller !== null,
    }));
    result.startTime = await page.evaluate(readStartTime);
    if (!result.fromWorker) {
        fail(`${what} did not come from the service worker, so it is no start from the cache.`);
    }
    await page.waitForTimeout(DWELL_MS);
    await page.close();
    await sleep(PAUSE_MS);
    return result;
}

async function measureRun(name, publishFolder, options, warmUpStarts) {
    const work = fs.mkdtempSync(path.join(os.tmpdir(), 'rsipe-measure-start-'));
    let running;
    let context;
    try {
        running = await startApp(publishFolder, options.db, path.join(work, 'app.log'));
        try {
            context = await chromium.launchPersistentContext(path.join(work, 'profile'), {
                channel: 'chrome',
                locale: 'nl-NL',
                viewport: { width: 412, height: 915 },
                // Headless Chrome reports a light device, and the app follows the device: dark draws
                // the base and the PR in the same palette.
                colorScheme: 'dark',
            });
        } catch (error) {
            fail(`could not start Google Chrome: install it, then run this again. (${error.message.split('\n')[0]})`);
        }
        await context.addInitScript(observeLargestPaint);

        const install = await context.newPage();
        const problems = collectProblems(install);
        const { product } = await (await context.newCDPSession(install)).send('Browser.getVersion');
        await install.goto(`${running.origin}/app/`);
        await waitFor(install, problems, 'the service worker to install',
            async () => (await navigator.serviceWorker.ready).active?.state === 'activated');
        await install.waitForTimeout(DWELL_MS);
        await install.close();

        for (let warmUp = 1; warmUp <= warmUpStarts; warmUp++) {
            await openStart(context, running.origin, `${name}: warm-up start ${warmUp}`);
        }
        const starts = [];
        for (let start = 1; start <= options.starts; start++) {
            const result = await openStart(context, running.origin, `${name}: start ${start}`);
            console.log(`${name}, start ${start}: ${result.startTime} ms (largest paint ${result.largestPaint ?? '-'} ms)`);
            starts.push(result);
        }
        return { starts, chrome: product };
    } finally {
        await context?.close().catch(error => console.warn(`compare-start: closing Chrome failed: ${error.message}`));
        if (running) {
            await stopApp(running);
        }
        fs.rmSync(work, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
    }
}

function report(lines) {
    const text = lines.join('\n');
    console.log(`\n${text}`);
    if (process.env.GITHUB_STEP_SUMMARY) {
        fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY, `${text}\n`);
    }
}

// In GitHub Actions also an annotation on the run, which takes one line.
function reportError(message) {
    if (process.env.GITHUB_ACTIONS) {
        const firstLine = message.split('\n')[0].replaceAll('%', '%25').replaceAll('\r', '%0D');
        console.error(`::error title=Start time::${firstLine}`);
    }
    console.error(`compare-start: ${message}`);
}

async function main() {
    const options = parseOptions(process.argv.slice(2));
    const order = [['A', options.folderA], ['B', options.folderB], ['B', options.folderB], ['A', options.folderA]];
    const runs = [];
    for (const [name, folder] of order) {
        console.log(`\nRun ${runs.length + 1} of ${order.length}: ${name === 'A' ? 'the base (A)' : 'the PR (B)'}, ${folder}`);
        const warmUpStarts = runs.length === 0 ? WARM_UP_STARTS_FIRST_RUN : WARM_UP_STARTS;
        runs.push({ name, ...await measureRun(name, folder, options, warmUpStarts) });
    }

    const of = (name, field) => runs.filter(run => run.name === name).flatMap(run => run.starts.map(start => start[field]));
    const start = verdict(of('A', 'startTime'), of('B', 'startTime'), MAX_SLOWER_PERCENT);
    const paintsA = of('A', 'largestPaint').filter(Number.isFinite);
    const paintsB = of('B', 'largestPaint').filter(Number.isFinite);
    const paint = paintsA.length > 0 && paintsB.length > 0 ? verdict(paintsA, paintsB, MAX_SLOWER_PERCENT) : null;
    const ms = value => `${Math.round(value)} ms`;
    const percent = value => `${value >= 0 ? '+' : ''}${value.toFixed(1)}%`;
    report([
        '## Start time',
        '',
        '| | Base (A) | PR (B) | Change |',
        '|---|---|---|---|',
        `| Start time, median of ${options.starts * 2} | ${ms(start.a)} | ${ms(start.b)} | ${percent(start.changePercent)} |`,
        paint ? `| Largest paint, median | ${ms(paint.a)} | ${ms(paint.b)} | ${percent(paint.changePercent)} |` : '| Largest paint | - | - | - |',
        '',
        `Runs in order, each the median of ${options.starts} starts: ${runs.map(run => `${run.name} ${ms(median(run.starts.map(s => s.startTime)))}`).join(', ')}.`,
        `Fails above ${percent(MAX_SLOWER_PERCENT)} on the start time. ${runs[0].chrome}, CPU slowdown ${CPU_SLOWDOWN}x, Dutch browser, 412 x 915 window.`,
    ]);

    if (start.slower) {
        reportError(`the PR's cached start is ${ms(start.b)}, ${percent(start.changePercent)} against the base's ${ms(start.a)} (limit ${percent(MAX_SLOWER_PERCENT)}). ` +
            'Rerun this job once to rule out noise. If it fails again, the PR adds work before the first screen: docs/fast-start.md says what to keep out of it and how to measure.');
        process.exitCode = 1;
    }
}

try {
    await main();
} catch (error) {
    reportError(error instanceof MeasureError ? error.message : error.stack);
    process.exitCode = 1;
}
