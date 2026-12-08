// The browser side of the ingredient bar on page 3 of the recipe editor: a tap on an ingredient puts
// its name into the step field where the author was typing. .NET can't read the cursor of a text
// field, so this file does it. An ES module that .NET imports when page 3 opens with
// JSHost.ImportAsync (Services/StepInsertScript.cs), so a start on another page loads nothing of it.
// tests/js/step-insert.test.mjs tests it, with fakes for the browser.

/**
 * Puts a name into a text at the selection. A space goes before the name when a character stands
 * there that isn't a space or "(", and after it when a letter or digit follows. The caret ends
 * right after the name.
 * @param {string} value
 * @param {number} start
 * @param {number} end
 * @param {string} name
 * @returns {{ value: string, caret: number }}
 */
export function insertName(value, start, end, name) {
    const before = value.slice(0, start);
    const after = value.slice(end);
    const lead = before.length > 0 && !/[\s(]$/u.test(before) ? ' ' : '';
    const trail = after.length > 0 && /^[\p{L}\p{N}]/u.test(after) ? ' ' : '';
    return { value: before + lead + name + trail + after, caret: before.length + lead.length + name.length };
}

/**
 * Makes the functions on top of an environment, so a test can pass a fake browser.
 * @param {{ document: any, Event: any }} env
 */
export function create(env) {
    // The step field that last had the focus.
    let last = null;

    function onFocus(event) {
        if (event.target?.matches?.('textarea[data-step-text]')) {
            last = event.target;
        }
    }

    return {
        // Starts tracking the focus. The field that has it already counts.
        init() {
            env.document.addEventListener('focusin', onFocus);
            onFocus({ target: env.document.activeElement });
        },

        // Page 3 closed.
        dispose() {
            env.document.removeEventListener('focusin', onFocus);
            last = null;
        },

        // Puts the name into the step field that last had the focus, at its cursor or selection. Without
        // one (or when it left the page), it goes to the end of the field with the id fallbackId. The
        // text goes in through an input event, so Blazor takes it as typed. Returns 'ok', 'none' when
        // there is no field to put it in, or 'full' when the field has no room for it.
        insert(name, fallbackId) {
            let target = last?.isConnected ? last : null;
            const atEnd = target === null;
            if (atEnd) {
                target = env.document.getElementById(fallbackId);
            }
            if (!target) {
                return 'none';
            }

            const start = atEnd ? target.value.length : target.selectionStart;
            const end = atEnd ? target.value.length : target.selectionEnd;
            const result = insertName(target.value, start, end, name);
            if (target.maxLength > 0 && result.value.length > target.maxLength) {
                return 'full';
            }

            target.value = result.value;
            target.dispatchEvent(new env.Event('input', { bubbles: true }));
            // The field keeps the focus, so the keyboard of a phone stays open.
            target.focus();
            target.setSelectionRange(result.caret, result.caret);
            last = target;
            return 'ok';
        },
    };
}

const script = create({
    get document() { return globalThis.document; },
    get Event() { return globalThis.Event; },
});

export const { init, dispose } = script;
export const insertAtCursor = script.insert;
