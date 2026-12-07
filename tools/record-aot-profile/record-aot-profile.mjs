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
// Then it starts the build, opens the app in Chrome with a Dutch browser language, and saves the
// list once the first screen is drawn.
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

function fail(message) {
    console.error(`record-aot-profile: ${message}`);
    process.exit(1);
}

function freePort() {
    return new Promise((resolve, reject) => {
        const server = net.createServer().once('error', reject).listen(0, '127.0.0.1', () => {
            const { port } = server.address();
            server.close(() => resolve(port));
        });
    });
}

let app;
let browser;
try {
    // The files git knows about, without bin, obj and node_modules.
    const files = spawnSync('git', ['-C', repoRoot, 'ls-files', '-co', '--exclude-standard'], { encoding: 'utf8' });
    if (files.status !== 0) {
        fail(`git ls-files failed: ${files.stderr}`);
    }
    for (const file of files.stdout.split('\n').filter(Boolean)) {
        if (fs.existsSync(path.join(repoRoot, file))) {
            fs.cpSync(path.join(repoRoot, file), path.join(copy, file));
        }
    }

    console.log('Publishing a build with the AOT profiler…');
    const publish = spawnSync('dotnet', ['publish', path.join(copy, 'src', 'RSipe.App'), '-c', 'Release',
        '-p:RecordAotProfile=true', '-o', publishFolder, '-nologo', '-v', 'q'], { stdio: 'inherit' });
    if (publish.status !== 0) {
        fail('dotnet publish failed (see above). It needs the wasm-tools workload: dotnet workload install wasm-tools');
    }

    const origin = `http://127.0.0.1:${await freePort()}`;
    app = spawn('dotnet', ['RSipe.App.dll'], {
        cwd: publishFolder,
        stdio: 'ignore',
        env: {
            ...process.env,
            ASPNETCORE_URLS: origin,
            ASPNETCORE_ENVIRONMENT: 'Production',
            // The app needs a database setting to start. The page below answers the health check
            // itself, so the database is never opened.
            ConnectionStrings__RSipe: `Data Source=${path.join(work, 'unused.db')}`,
        },
    });
    let started = false;
    for (let attempt = 0; attempt < 80 && !started; attempt++) {
        started = await fetch(`${origin}/app/`).then(response => response.ok, () => false);
        if (!started) {
            await new Promise(resolve => setTimeout(resolve, 250));
        }
    }
    if (!started) {
        fail(`the app did not answer on ${origin} within 20 s.`);
    }

    try {
        browser = await chromium.launch({ channel: 'chrome' });
    } catch (error) {
        fail(`could not start Google Chrome: install it, then run this again. (${error.message.split('\n')[0]})`);
    }
    const page = await browser.newPage({ locale: 'nl-NL' });
    // A healthy API, so the start takes the usual path: the answer shown and cached.
    await page.route('**/api/v1/health', route => route.fulfill({ json: { status: 'ok', version: '0.0.0' } }));
    await page.goto(`${origin}/app/`);
    await page.waitForFunction(() => /\d+ ms/.test(document.querySelector('#start-time')?.textContent ?? ''), null, { timeout: 30000 });
    // Also the work just after the first screen: the health check, the update banner, the focus.
    await page.waitForTimeout(1500);

    const bytes = await page.evaluate(async () => {
        const runtime = globalThis.getDotnetRuntime(0);
        const exports = await runtime.getAssemblyExports('RSipe.Client.dll');
        await exports.RSipe.Client.AotProfile.AotProfileRecorder.StopAsync();
        const data = runtime.INTERNAL.aotProfileData;
        return data ? Array.from(data) : null;
    });
    if (!bytes || bytes.length === 0) {
        fail('the AOT profiler handed over no data. Check the browser console of a -p:RecordAotProfile=true build.');
    }

    fs.writeFileSync(output, Buffer.from(bytes));
    console.log(`Saved ${(bytes.length / 1024).toFixed(0)} KiB to ${path.relative(repoRoot, output)}. Commit it.`);
} finally {
    await browser?.close();
    if (app && app.exitCode === null) {
        // Windows keeps the files of a running process locked, so wait for it to end.
        const exited = new Promise(resolve => app.once('exit', resolve));
        app.kill();
        await exited;
    }
    fs.rmSync(work, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
