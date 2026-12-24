# render-icons

Draws the RSipe app icons from `logo.svg`, in the installed Google Chrome. The PNGs are committed; CI does not run this.

Change the logo: edit `logo.svg` (a 512 x 512 square that fills its whole area with the background colour), then run:

```bash
cd tools/render-icons
npm ci
node render-icons.mjs
```

It writes each icon to the folder it is served from: `rsipe-logo-192.png` into `src/RSipe.Client/wwwroot/icons/` (under `/app/`, cached for offline use), `rsipe-logo-512.png` and `rsipe-logo-maskable-512.png` into `src/RSipe.App/wwwroot/img/` (served at `/img/`, outside the first download of `/app`). Options: `--svg <file>` and `--out <folder>` (writes all three into one folder instead).

`deploy/rsipe-fallback.html`, the page shown when the app is down, holds a copy of the logo's shapes: change it too (`FallbackPageTests` compares them), and install it on the server by hand ([Connection](../../docs/features/connection.md#on-the-server)).

`docs/logo.svg`, the picture at the top of the root README, holds the same shapes at 96 x 96 with rounded corners: change it too (`FallbackPageTests` compares them).

- **Maskable check:** Android may cut the maskable icon to a circle of 80% of its width. The script fails, and names the pixel, when anything but the background colour lies outside that circle. When the logo only touches the edge of the circle (the R's stem corners do), the maskable icon draws the logo at 98%.
- **New logo, new file names:** Chrome on Android doesn't download an icon again while its URL stays the same. Change the file names in `ICONS` in `render-icons.mjs`, then the manifest, `index.html`, both pages of `src/RSipe.App/wwwroot/`, `SharePageRenderer.cs`, `src/RSipe.Client/Layout/AppTitle.razor`, `src/RSipe.Client/wwwroot/service-worker.published.js` (the reminder notification's icon) and the tests that name them.
- **Tests:** `node --test` in this folder. It runs the script on a logo that breaks the maskable rule, so it needs Chrome.
- **Why Chrome and a profile file:** Chrome tests for an empty Windows password with a real sign-in at the start of each new profile, which counts as a failed sign-in. The script starts Chrome with a profile that already holds the answer, made by `../chrome-profile.mjs` (shared with the other tools).

Full description: [Theme](../../docs/features/theme.md#colours-outside-the-variables).
