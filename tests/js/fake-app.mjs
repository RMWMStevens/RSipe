// The fake browser the tests of src/RSipe.Client/wwwroot/js/app.js share: it runs the real file once
// in a vm context. Not a test itself (the name has no .test), so `node --test tests/js/*.test.mjs`
// skips it. A new browser call at the top of app.js needs its default fake here.
import fs from 'node:fs';
import vm from 'node:vm';

const appScript = fs.readFileSync(new URL('../../src/RSipe.Client/wwwroot/js/app.js', import.meta.url), 'utf8');

const noop = () => {};

// Runs app.js once and returns { page, values, warnings }: the page's global object, the stored
// localStorage values, and what app.js sent to console.warn.
//   navigator: the page's navigator, instead of { language: 'en' }. It has no serviceWorker, so
//              app.js skips the worker.
//   document:  fields for the default document (documentElement, addEventListener, querySelector).
//   stored:    the localStorage values, or null for a browser that blocks localStorage.
//   globals:   the page's other globals. One with the name of a default replaces that default.
export function runApp({ navigator = { language: 'en' }, document = {}, stored = {}, globals = {} } = {}) {
    const values = new Map(Object.entries(stored ?? {}));
    const warnings = [];
    const page = vm.createContext({
        navigator,
        document: { baseURI: 'http://rsipe.test/app/', documentElement: { lang: '', dataset: {} }, addEventListener: noop, querySelector: () => null, ...document },
        addEventListener: noop,
        URL,
        history: { state: null, pushState: noop, replaceState: noop, back: noop },
        location: { href: 'http://rsipe.test/app/', pathname: '/app/' },
        console: { ...console, warn: (...args) => warnings.push(args.join(' ')) },
        ...globals,
    });
    if (stored === null) {
        Object.defineProperty(page, 'localStorage', { get() { throw new Error('localStorage is blocked'); } });
    } else {
        page.localStorage = { getItem: key => values.get(key) ?? null, setItem: (key, value) => values.set(key, value), removeItem: key => values.delete(key) };
    }
    page.window = page;
    vm.runInContext(appScript, page, { filename: 'app.js' });
    return { page, values, warnings };
}
