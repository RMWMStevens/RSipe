// The rule for a maskable icon: Android may cut it to a circle of 80% of its width, so everything
// that is not the background colour must lie inside that circle.

// Returns the first pixel, as { x, y }, whose colour is not the background and whose centre is
// outside the circle, or null. The background is the colour of the top left pixel. `pixels` is RGBA,
// row by row, for a square image of `size` pixels. Any difference counts, so an anti-aliased edge
// pixel that only touches the outside is found too.
export function findOutsidePixel(pixels, size) {
    const radius = size * 0.4;
    const middle = size / 2;
    const [r, g, b, a] = pixels;
    for (let y = 0; y < size; y++) {
        for (let x = 0; x < size; x++) {
            const i = (y * size + x) * 4;
            const isBackground = pixels[i] === r && pixels[i + 1] === g && pixels[i + 2] === b && pixels[i + 3] === a;
            if (isBackground) continue;
            if (Math.hypot(x + 0.5 - middle, y + 0.5 - middle) > radius) return { x, y };
        }
    }
    return null;
}
