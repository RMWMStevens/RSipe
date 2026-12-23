// Tests the view pick of src/RSipe.App/wwwroot/js/landing.js: it runs the real file in a fake
// browser and checks <html data-platform>, <html data-device> and the jump into the app. Needs only
// Node. From the repo root: node --test tests/js/*.test.mjs
import assert from 'node:assert/strict';
import fs from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const landingScript = fs.readFileSync(new URL('../../src/RSipe.App/wwwroot/js/landing.js', import.meta.url), 'utf8');

const iPhone = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1';
const iPad = 'Mozilla/5.0 (iPad; CPU OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1';
const mac = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/18.0 Safari/605.1.15';
const android = 'Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 Chrome/140.0 Mobile Safari/537.36';
const windows = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0 Safari/537.36';

// Runs landing.js once on a device with this user agent. Returns the <html> dataset, the paths the
// page jumped to, and the events it listens for. A new browser call in landing.js needs its fake here.
function runLanding(userAgent, { maxTouchPoints = 0, standalone = false, hash = '' } = {}) {
    const dataset = {};
    const replaced = [];
    const windowEvents = [];
    const page = vm.createContext({
        navigator: { userAgent, maxTouchPoints },
        document: { documentElement: { dataset }, addEventListener() {}, getElementById: () => null },
        console: { ...console, warn() {} },
    });
    page.window = page;
    page.matchMedia = query => ({ matches: standalone && query === '(display-mode: standalone)' });
    page.location = { hash, replace: path => replaced.push(path) };
    page.addEventListener = name => windowEvents.push(name);
    vm.runInContext(landingScript, page, { filename: 'landing.js' });
    return { dataset: { ...dataset }, replaced, windowEvents };
}

test('the installed app stays on the page for the link to the form that asks for an invite', () => {
    const { dataset, replaced } = runLanding(android, { standalone: true, hash: '#join' });

    assert.equal(dataset.platform, 'installed');
    assert.deepEqual(replaced, []);
});

test('an iPhone gets the iOS view, with no device', () => {
    const { dataset } = runLanding(iPhone, { maxTouchPoints: 5 });

    assert.equal(dataset.platform, 'ios');
    assert.equal(dataset.device, undefined);
});

test('an iPad gets the iOS view for the iPad', () => {
    const { dataset } = runLanding(iPad, { maxTouchPoints: 5 });

    assert.equal(dataset.platform, 'ios');
    assert.equal(dataset.device, 'ipad');
});

test('a Mac with a touch screen is an iPad in desktop mode', () => {
    const { dataset } = runLanding(mac, { maxTouchPoints: 5 });

    assert.equal(dataset.platform, 'ios');
    assert.equal(dataset.device, 'ipad');
});

test('a Mac without a touch screen gets the PC view', () => {
    const { dataset } = runLanding(mac, { maxTouchPoints: 0 });

    assert.equal(dataset.platform, undefined);
    assert.equal(dataset.device, undefined);
});

test('an Android phone gets the Android view and listens for the install prompt', () => {
    const { dataset, windowEvents } = runLanding(android, { maxTouchPoints: 5 });

    assert.equal(dataset.platform, 'android');
    assert.ok(windowEvents.includes('beforeinstallprompt'));
});

test('a PC gets the PC view and no install prompt', () => {
    const { dataset, windowEvents } = runLanding(windows);

    assert.equal(dataset.platform, undefined);
    assert.ok(!windowEvents.includes('beforeinstallprompt'));
});

test('the installed app jumps into /app/ and picks no view', () => {
    const { dataset, replaced } = runLanding(android, { maxTouchPoints: 5, standalone: true });

    assert.equal(dataset.platform, 'installed');
    assert.deepEqual(replaced, ['/app/']);
});

test('a browser tab does not jump into the app', () => {
    const { replaced } = runLanding(android, { maxTouchPoints: 5 });

    assert.deepEqual(replaced, []);
});
