# Splitting big files

Source: the feature "Seen nearby: big file splits", on 2026-12-14. Only Roel's decisions are here.

## 1. When does the split of the big files start?

**Decision:** after the 4 other Seen nearby groups merge (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **After the 4 merge (chosen, recommended):** no moved code clashes with their edits.
- Start now: conflicts in 5 files at merge (`RecipePage`, `CookingPage`, `RecipeOrchestrator`, `PhotoApiTests`, the `app.js` tests).

**Why:** those groups edit lines in files this change splits. **Undo:** easy, only timing.

## 2. How is `app.css` split?

**Decision:** about 6 files linked from `index.html`, with the palettes and the start animation staying in `app.css`, kept only if the start time on the phone shows no slowdown beyond noise (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **About 6 files linked from `index.html` (chosen, recommended):** kept only if the start time on the phone shows no slowdown beyond noise.
- Join the source files into one `app.css` at build time with an MSBuild step.
- Leave it as one file.

**Why:** no build step, the service worker caches new files by itself, the cascade order stays. **Undo:** easy, join the files back.

**Replaced by** [record 1 of Download size](20261224-download-size.md#1-what-else-is-cut-from-the-first-download) (2026-12-24), in part: the publish joins the files into one `css/app.css`; the source files stay split.

## 3. How is `RecipeOrchestrator` split?

**Decision:** the static helpers go to `RecipeVisibility` and `RecipeMapping`, the rest to partial files of at most 15,000 bytes (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Static classes plus partial files (chosen, recommended).**
- Static classes only: about 25 KB stays in one file.
- Partial files only: a pattern the code does not use yet.
- Separate services: dependency injection, 8 handlers, 3 injections, 12 docs pages.

**Why:** `RecipeRules` already uses the static style, and nothing changes in behaviour. **Undo:** easy, code move only.

## 4. Which client files are split?

**Decision:** `CookingPage` only; `RecipePage` follows from the same feature (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **`CookingPage` only (chosen, recommended).**
- `CookingPage` and `VariationsEditor`.
- All three, with print, share and dialog moved out of `app.js` into modules loaded on demand.
- None now.

**Why:** `CookingPage` grew most; `app.js` is on the start path, so it waits. **Undo:** easy.
