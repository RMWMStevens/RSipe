// The browser side of the recipe type buttons (Components/TypePicker.razor): how many types fit on
// the first line next to the "…" button. .NET can't measure the width of a chip, so this file does it.
// An ES module that .NET imports when a type picker shows, with JSHost.ImportAsync
// (Services/TypeRowScript.cs), so a start that shows no picker loads nothing of it.
// tests/js/type-row.test.mjs tests it, with fakes for the browser.

/**
 * How many chips fit on one line. All of them when they fit without the "…" button; else as many as fit
 * together with it.
 * @param {number[]} widths The width of each chip, in order.
 * @param {number} moreWidth The width of the "…" button.
 * @param {number} available The width of the line.
 * @param {number} gap The space between two items.
 * @returns {number}
 */
export function fitCount(widths, moreWidth, available, gap) {
    // A little room is kept: a line that fits to the last pixel can still wrap after rounding.
    const room = available - 0.5;
    const all = widths.reduce((sum, width) => sum + width, 0) + gap * Math.max(0, widths.length - 1);
    if (all <= room) {
        return widths.length;
    }

    let used = moreWidth;
    let count = 0;
    for (const width of widths) {
        if (used + gap + width > room) {
            break;
        }
        used += gap + width;
        count++;
    }
    // At least one type shows, so the line is never only "…".
    return Math.max(1, count);
}

/**
 * How much a transform of the line or of an element around it scales it: its drawn width over its layout width.
 * 1 when nothing scales it, and when the widths can't tell (a fake browser, a line with no width). The layout width is a
 * whole number, so a difference under 1% is rounding, not a scale.
 * @param {{ getBoundingClientRect?: () => { width: number }, offsetWidth?: number }} row
 * @returns {number}
 */
export function scaleOf(row) {
    const drawn = row.getBoundingClientRect?.().width;
    const layout = row.offsetWidth;
    if (!(drawn > 0 && layout > 0)) {
        return 1;
    }

    const scale = drawn / layout;
    return Math.abs(scale - 1) < 0.01 ? 1 : scale;
}

/**
 * Makes the functions on top of an environment, so a test can pass a fake browser.
 * @param {{ document: any, getComputedStyle: (element: any) => any, ResizeObserver: any }} env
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
        // Starts watching the line with the id rowId, and tells onFit how many chips fit: now, and each
        // time the line changes width. measureId is the row with a copy of each chip.
        observe(rowId, measureId, callback) {
            stop();
            row = env.document.getElementById(rowId);
            measureRow = env.document.getElementById(measureId);
            onFit = callback;
            if (!row || !measureRow) {
                return;
            }

            observer = new env.ResizeObserver(measure);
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
});

export const { observe, stop } = script;
