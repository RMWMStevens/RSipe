// The sums of compare-start.mjs, apart from Chrome, so compare-start.test.mjs can test them.

/** A problem that stops the comparison; its message says what to fix. */
export class MeasureError extends Error { }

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
            throw new MeasureError(`build ${name} has a missing or bad start time: [${times.join(', ')}]`);
        }
    }
    const a = median(timesA);
    const b = median(timesB);
    const changePercent = ((b - a) / a) * 100;
    return { a, b, changePercent, slower: changePercent > maxSlowerPercent };
}
