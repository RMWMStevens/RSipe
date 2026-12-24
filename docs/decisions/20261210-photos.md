# Photos

Source: the features "Dish photo and box photo", "Import page: short title, photo picker, info icon, language pill", "Photo pick loading state" and "Check Photo pick loading state after the merge", 2026-12-10 to 2026-12-23. Only Roel's decisions are here.

## 1. Where does the server keep the photos?

**Decision:** in a folder on the server's disk, with a row per photo in the database (Roel, 2026-12-10, against the recommended option). The folder sits inside the app's data folder, so the app's sandbox needs no change.

**Alternatives**
- **In a folder on disk (chosen):** the database stays small. The backup scripts, the copy before each migration and the restore steps must take the photo folder too, with steps for Roel on the VPS and the home server, and a clean-up for files whose recipe is gone.
- In the database (recommended): a photo table with the picture bytes. Backups and restore keep working as they are, with no server steps. The database grows by at most 900 KiB per photo, and every copy (30 on the home server, up to 5 on the VPS) holds all photos.

**Why:** Roel's choice; the plan already said "on disk". **Undo:** costly: a migration, moving the files, the backup scripts and server steps.

## 2. Where do photos show?

**Decision:** on the recipe page, on the list cards (also in search results) and on the shared page, not on the printed page (Roel, 2026-12-10). The shared link's chat preview uses the photo (already in the plan).

**Alternatives** (Roel could pick every place)
- **Recipe page (chosen):** at the top, under the title, at full column width.
- **List cards (chosen):** a small square on each card. The browser uploads a small second version for it, which makes the build bigger.
- **Shared page (chosen):** at the top of the read-only page, as well as in the chat preview.
- Printed page (not chosen): the print layout is dark ink on white to save ink, and a photo costs a lot of ink.

**Why:** Roel's choice. **Undo:** cheap; each place can be added or removed on its own, and photos on the print page can be added later.

## 3. Is the box photo built now, together with the dish photo?

**Decision:** yes, both now (Roel, 2026-12-10). The box photo field only shows for a product recipe. A product recipe's card shows the box photo; its page shows both.

**Alternatives**
- **Both now (chosen):** same table and upload, with a kind. Small extra effort.
- Dish photo only: the box photo stays in the plan as its own row for later, for example with the barcode scan. Less to build now.

**Why:** small extra effort, same code. **Undo:** cheap.

## 4. Which photo picker does the Import page get?

**Decision:** a tile with thumbnails: the tile is the label of a hidden file input, and the picked pages show as thumbnails with their page number and a Remove button (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **A tile with thumbnails (chosen):** a big target that shows the picks and their page order.
- An "Add photo" outline button like the editor's had: smaller, and the picks stay invisible.

**Why:** big target, shows the picks and their order. **Undo:** easy, client.

## 5. Do the dish and box photo fields get the same tile?

**Decision:** yes: while the field holds no photo it shows the same tile as the import's picker, with "Add photo" (Roel, 2026-12-20, from the autopilot question).

**Alternatives**
- **The same tile when empty (chosen):** one look for every photo picker.
- Leave the outline button: the editor keeps its old look, and the two pickers differ.

**Why:** one look for every photo picker. **Undo:** easy.

## 6. How does a photo field look while a picked photo is made ready?

**Decision:** a grey block in the photo's place at its full size, 16:9 like the preview, with the app's sweep and the words "Getting the photo ready…" (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **A grey block in the photo's place (chosen):** the photo fills the same place, so the page does not move again.
- The tile stays, with the sweep and the words, and the old photo stays under the sweep with Change photo: the page moves when the photo comes.

**Why:** the app's own loading look, no second jump. **Undo:** easy, the app only.

## 7. How does a member get out of a photo that takes very long?

**Decision:** a stop button on the busy photo (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **A stop button (chosen):** the member decides how long is too long.
- A time limit of 30 seconds: no extra button, but a slow download that needs longer never works.
- Neither: least to build, but then only Back helps, which drops what was typed since the last save.

**Why:** Next is off meanwhile, so a slow photo must not hold the recipe. **Undo:** easy, the app only.

## 8. Does the wait for a photo's upload get a sign?

**Decision:** yes: "Sending the photo…" under the buttons, on all three editor pages (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **A line under the button (chosen):** the same with one button and with two.
- The button says it: page 3 must remember which button was tapped.
- Leave it: only the faded button.

**Why:** the same silence as at the pick. **Undo:** easy, the app only.

## 9. How does the browser encode the JPEG?

**Decision:** with `canvas.toDataURL`, which encodes at once; the script turns the text into bytes itself (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **`toDataURL` (chosen):** a few lines in one file, and it fixes the photo import too. The page stops for 34 to 51 ms per try on the Zenfone (first quality step, 1600 px photo with real detail, measured 2026-12-24).
- A worker with `OffscreenCanvas`: the page would never stop, but it needs an extra script file, messages and a second way for browsers that can't do it.
- Leave `toBlob`: a photo would still take seconds too long now and then, with the save buttons off.

**Why:** Chromium runs `toBlob` for a JPEG only when the page is idle and forces it after a time-out (6.7 s on Windows), so the grey block could stay for seconds with nothing to wait for. **Undo:** easy, app only.
