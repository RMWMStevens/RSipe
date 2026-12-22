// The browser side of the recipe type buttons (Components/TypePicker.razor): how many types fit on
// the first two lines, with the "…" button at the end of the second. .NET can't measure the width of a chip, so this file does it.
// An ES module that .NET imports when a type picker shows, with JSHost.ImportAsync
// (Services/TypeRowScript.cs), so a start that shows no picker loads nothing of it.
// tests/js/type-row.test.mjs tests it, with fakes for the browser.

// How many lines of chips the picker shows before "…".
const lineCount = 2;

// How many lines the items take when they wrap the way the browser wraps them: an item that does not fit
// after the ones before it on its line starts the next line.
function linesTaken(items, room, gap) {
    let lines = 1;
    let used = 0;
    for (const width of items) {
        if (used > 0 && used + gap + width > room) {
            lines++;
            used = width;
        } else {
            used += (used > 0 ? gap : 0) + width;
        }
    }
    return lines;
}

/**
 * How many chips fit on the first lines. All of them when they fit on that many lines without the "…" button;
 * else as many as fit on those lines together with it, which comes last.
 * @param {number[]} widths The width of each chip, in order.
 * @param {number} moreWidth The width of the "…" button.
 * @param {number} available The width of a line.
 * @param {number} gap The space between two items.
 * @returns {number}
 */
export function fitCount(widths, moreWidth, available, gap) {
    // A little room is kept: a line that fits to the last pixel can still wrap after rounding.
    const room = available - 0.5;
    if (linesTaken(widths, room, gap) <= lineCount) {
        return widths.length;
    }

    let count = 0;
    while (count < widths.length && linesTaken([...widths.slice(0, count + 1), moreWidth], room, gap) <= lineCount) {
        count++;
    }
    // At least one type shows, so the lines are never only "…".
    return Math.max(1, count);
}

/**
 * How much a transform of the line or of an element around it scales it: its drawn width over its layout width.
 * 1 when nothing scales it, and when the widths can't tell (a line with no width). The layout width is a
 * whole number, so a difference under 1% is rounding, not a scale.
 * @param {{ getBoundingClientRect: () => { width: number }, offsetWidth: number }} row
 * @returns {number}
 */
export function scaleOf(row) {
    const drawn = row.getBoundingClientRect().width;
    const layout = row.offsetWidth;
    if (!(drawn > 0 && layout > 0)) {
        return 1;
    }

    const scale = drawn / layout;
    return Math.abs(scale - 1) < 0.01 ? 1 : scale;
}

/**
 * Makes the functions on top of an environment, so a test can pass a fake browser.
 * @param {{ document: any, getComputedStyle: (element: any) => any, ResizeObserver: any, requestAnimationFrame: (callback: () => void) => any }} env
 */
export function create(env) {
    let row = null;
    let measureRow = null;
    let onFit = null;
    let observer = null;
    let last = -1;

    // The measuring row holds a copy of every chip, then the "…" button, at their natural widths.
    function measure() {
        if (!row?.isConnected || !measureRow?.isConnected || !onFit) {
            return;
        }

        const items = [...measureRow.children];
        const more = items.pop();
        if (!more) {
            return;
        }

        // A picker inside a popover that is growing in (a scale) measures too small: the chip widths are divided by that scale.
        const scale = scaleOf(row);
        const widths = items.map(item => item.getBoundingClientRect().width / scale);
        const gap = Number.parseFloat(env.getComputedStyle(row).columnGap) || 0;
        const count = fitCount(widths, more.getBoundingClientRect().width / scale, row.clientWidth, gap);
        if (count !== last) {
            last = count;
            onFit(count);
        }
    }

    function stop() {
        observer?.disconnect();
        observer = null;
        row = null;
        measureRow = null;
        onFit = null;
        last = -1;
    }

    return {
        // Starts watching the row with the id rowId, and tells onFit how many chips fit: now, and each
        // time the row changes width. measureId is the row with a copy of each chip.
        observe(rowId, measureId, callback) {
            stop();
            row = env.document.getElementById(rowId);
            measureRow = env.document.getElementById(measureId);
            onFit = callback;
            if (!row || !measureRow) {
                return;
            }

            // In the next frame: a new count inside the observer's own call changes the row again, and the browser then
            // reports "ResizeObserver loop completed with undelivered notifications".
            observer = new env.ResizeObserver(() => env.requestAnimationFrame(measure));
            observer.observe(row);
            measure();
            // A web font that arrives later changes the widths of the chips.
            env.document.fonts?.ready?.then(measure);
        },

        // The picker closed.
        stop,
    };
}

const script = create({
    get document() { return globalThis.document; },
    getComputedStyle: element => globalThis.getComputedStyle(element),
    get ResizeObserver() { return globalThis.ResizeObserver; },
    requestAnimationFrame: callback => globalThis.requestAnimationFrame(callback),
});

export const { observe, stop } = script;
