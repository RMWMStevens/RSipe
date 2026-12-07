// Compares the cached start of two RSipe builds in Google Chrome, and fails when the second build is
// more than a limit slower than the first. .github/workflows/start-time.yml runs it on a PR, with the
// base as A and the PR as B. It also runs on a PC with Google Chrome:
//   cd tools/measure-start
//   npm ci
//   node compare-start.mjs <publish folder A> <publish folder B> --db <SQLite file>
//
// Each publish folder is the output of .github/scripts/publish-app.sh. The SQLite file must hold
// every migration of both builds: the health check answers 503 otherwise, and this script stops.
//
// It measures in the order A B B A, so a machine that gets slower during the runs slows both builds
// alike. Each run starts the build, opens a new Chrome profile, installs the app with one visit, does
// one warm-up start, then the counted starts from the cache, each in a new tab with a CPU slowdown.
// The number is the app's own start time (#start-time): from navigation start to the first render.
//
// Options:
//   --db <file>          the SQLite file (required)
//   --starts <n>         counted starts per run (default 5)
//   --cpu <rate>         CPU slowdown (default 4)
//   --max-slower <pct>   fail when B's median is more than this % above A's (default 10)
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import net from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

// Time on the page after each start, so Chrome can write its code cache, and the pause before the
// next start. The R6 measurements used the same values.
const DWELL_MS = 3000;
const PAUSE_MS = 1500;
const WAIT_MS = 60000;

class MeasureError extends Error { }

function fail(message) {
    throw new MeasureError(message);
}

/** Returns the middle value, or the mean of the two middle values for an even count. */
export function median(values) {
    if (values.length === 0) {
        throw new MeasureError('median of no values');
    }
    const sorted = [...values].sort((a, b) => a - b);
    const middle = Math.floor(sorted.length / 2);
    return sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
}

/** Returns both medians, B's change against A in %, and whether that is above the limit. */
export function verdict(timesA, timesB, maxSlowerPercent) {
    for (const [name, times] of [['A', timesA], ['B', timesB]]) {
        if (times.length === 0 || times.some(time => !Number.isFinite(time) || time <= 0)) {
            fail(`build ${name} has a missing or bad start time: [${times.join(', ')}]`);
        }
    }
    const a = median(timesA);
    const b = median(timesB);
    const changePercent = ((b - a) / a) * 100;
    return { a, b, changePercent, slower: changePercent > maxSlowerPercent };
}

function parseOptions(args) {
    const [folderA, folderB, ...rest] = args;
    const option = (name, fallback) => {
        const index = rest.indexOf(`--${name}`);
        return index >= 0 ? rest[index + 1] : fallback;
    };
    const options = {
        folderA,
        folderB,
        db: option('db'),
        starts: Number(option('starts', 5)),
        cpu: Number(option('cpu', 4)),
        maxSlower: Number(option('max-slower', 10)),
    };
    if (!folderA || !folderB || !options.db) {
        fail('usage: node compare-start.mjs <publish folder A> <publish folder B> --db <SQLite file> [--starts 5] [--cpu 4] [--max-slower 10]');
    }
    for (const folder of [folderA, folderB]) {
        if (!fs.existsSync(path.join(folder, 'RSipe.App.dll'))) {
            fail(`${folder} holds no RSipe.App.dll: give the output folder of .github/scripts/publish-app.sh`);
        }
    }
    if (!fs.existsSync(options.db)) {
        fail(`the SQLite file ${options.db} does not exist: run the migration bundle against it first`);
    }
    if (![options.starts, options.cpu, options.maxSlower].every(value => Number.isFinite(value) && value > 0)) {
        fail('--starts, --cpu and --max-slower must be numbers above 0');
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
            ConnectionStrings__RSipe: `Data Source=${path.resolve(db)}`,
        },
    });
    fs.closeSync(log);
    let status = 'no answer';
    for (let attempt = 0; attempt < 80; attempt++) {
        if (app.exitCode !== null) {
            fail(`the app in ${publishFolder} stopped with exit code ${app.exitCode}:\n${fs.readFileSync(appLog, 'utf8')}`);
        }
        status = await fetch(`${origin}/api/v1/health`).then(response => response.status, () => 'no answer');
        if (status === 200) {
            return { app, origin };
        }
        await sleep(250);
    }
    await stopApp(app);
    const hint = status === 503 ? ' A 503 means the SQLite file misses a migration of this build.' : '';
    fail(`the health check of ${publishFolder} gave ${status} for 20 s.${hint}\n${fs.readFileSync(appLog, 'utf8')}`);
}

async function stopApp(app) {
    if (app.exitCode === null) {
        // Windows keeps the files of a running process locked, so wait for it to end.
        const exited = new Promise(resolve => app.once('exit', resolve));
        app.kill();
        await exited;
    }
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

async function openStart(context, origin, cpu, what) {
    const page = await context.newPage();
    const problems = collectProblems(page);
    const cdp = await context.newCDPSession(page);
    await cdp.send('Emulation.setCPUThrottlingRate', { rate: cpu });
    await page.goto(`${origin}/app/`);
    await waitFor(page, problems, `the first screen (${what})`,
        () => /\d+ ms/.test(document.querySelector('#start-time')?.textContent ?? ''));
    // The largest paint can come just after the first render.
    await page.waitForTimeout(300);
    const result = await page.evaluate(() => ({
        startTime: Number((document.querySelector('#start-time')?.textContent ?? '').replace(/\D/g, '')),
        largestPaint: window.__rsipeLargestPaint ?? null,
        fromWorker: navigator.serviceWorker.controller !== null,
    }));
    if (!result.fromWorker) {
        fail(`${what} did not come from the service worker, so it is no start from the cache.`);
    }
    await page.waitForTimeout(DWELL_MS);
    await page.close();
    await sleep(PAUSE_MS);
    return result;
}

async function measureRun(chromium, name, publishFolder, options) {
    const work = fs.mkdtempSync(path.join(os.tmpdir(), 'rsipe-measure-start-'));
    const appLog = path.join(work, 'app.log');
    const { app, origin } = await startApp(publishFolder, options.db, appLog);
    let context;
    try {
        try {
            context = await chromium.launchPersistentContext(path.join(work, 'profile'), {
                channel: 'chrome',
                locale: 'nl-NL',
                viewport: { width: 412, height: 915 },
            });
        } catch (error) {
            fail(`could not start Google Chrome: install it, then run this again. (${error.message.split('\n')[0]})`);
        }
        await context.addInitScript(observeLargestPaint);
        if (name === 'B') {
            // TEMPORARY control for the catch test: 260 ms of busy work at the start of every B page.
            await context.addInitScript(() => { const end = performance.now() + 260; while (performance.now() < end) { /* busy */ } });
        }

        const install = await context.newPage();
        const problems = collectProblems(install);
        const { product } = await (await context.newCDPSession(install)).send('Browser.getVersion');
        await install.goto(`${origin}/app/`);
        await waitFor(install, problems, 'the service worker to install',
            async () => (await navigator.serviceWorker.ready).active?.state === 'activated');
        await install.waitForTimeout(DWELL_MS);
        await install.close();

        await openStart(context, origin, options.cpu, `${name}: the warm-up start`);
        const starts = [];
        for (let start = 1; start <= options.starts; start++) {
            const result = await openStart(context, origin, options.cpu, `${name}: start ${start}`);
            console.log(`${name}, start ${start}: ${result.startTime} ms (largest paint ${result.largestPaint ?? '-'} ms)`);
            starts.push(result);
        }
        return { starts, chrome: product };
    } finally {
        await context?.close().catch(error => console.warn(`compare-start: closing Chrome failed: ${error.message}`));
        await stopApp(app);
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

async function main() {
    const options = parseOptions(process.argv.slice(2));
    const { chromium } = await import('playwright');
    const order = [['A', options.folderA], ['B', options.folderB], ['B', options.folderB], ['A', options.folderA]];
    const runs = [];
    for (const [name, folder] of order) {
        console.log(`\nRun ${runs.length + 1} of ${order.length}: ${name === 'A' ? 'the base (A)' : 'the PR (B)'}, ${folder}`);
        runs.push({ name, ...await measureRun(chromium, name, folder, options) });
    }

    const of = (name, field) => runs.filter(run => run.name === name).flatMap(run => run.starts.map(start => start[field]));
    const start = verdict(of('A', 'startTime'), of('B', 'startTime'), options.maxSlower);
    const paintsA = of('A', 'largestPaint').filter(Number.isFinite);
    const paintsB = of('B', 'largestPaint').filter(Number.isFinite);
    const paint = paintsA.length > 0 && paintsB.length > 0 ? verdict(paintsA, paintsB, options.maxSlower) : null;
    const ms = value => `${Math.round(value)} ms`;
    const percent = value => `${value >= 0 ? '+' : ''}${value.toFixed(1)}%`;
    const count = options.starts * 2;
    report([
        '## Start time',
        '',
        '| | Base (A) | PR (B) | Change |',
        '|---|---|---|---|',
        `| Start time, median of ${count} | ${ms(start.a)} | ${ms(start.b)} | ${percent(start.changePercent)} |`,
        paint ? `| Largest paint, median | ${ms(paint.a)} | ${ms(paint.b)} | ${percent(paint.changePercent)} |` : '| Largest paint | - | - | - |',
        '',
        `Runs in order, each the median of ${options.starts} starts: ${runs.map(run => `${run.name} ${ms(median(run.starts.map(s => s.startTime)))}`).join(', ')}.`,
        `Fails above ${percent(options.maxSlower)} on the start time. ${runs[0].chrome}, CPU slowdown ${options.cpu}x, Dutch browser, 412 x 915 window.`,
    ]);

    if (start.slower) {
        const message = `the PR's cached start is ${ms(start.b)}, ${percent(start.changePercent)} against the base's ${ms(start.a)} (limit ${percent(options.maxSlower)}). ` +
            'Rerun this job once to rule out noise. If it fails again, the PR adds work before the first screen: compare the base and the PR on the phone to find it.';
        console.error(process.env.GITHUB_ACTIONS ? `::error title=Start time::${message}` : `compare-start: ${message}`);
        process.exitCode = 1;
    }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) {
    try {
        await main();
    } catch (error) {
        console.error(`compare-start: ${error instanceof MeasureError ? error.message : error.stack}`);
        process.exitCode = 1;
    }
}
