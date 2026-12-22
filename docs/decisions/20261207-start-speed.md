# Start speed and the start animation

Source: project notes and the features "Small whole-app fixes", "Seen nearby: CI, tools and tests", "Week plan, freezer reminders, add to shopping list", "Admin page for ingredients", "Nutrition per portion on recipes", "Bug list 2026-12-19", "Fix the download size check on main after the photo import merge", "Strip comments from the wwwroot CSS and JS at publish", "Seen nearby 2026-12-21", "Speed review: fewer round trips and faster queries" and "Speed review: smaller download and precompiled server", and the maintenance pass of 2026-12-22. Dates: 2026-12-07 to 2026-12-22. Only Roel's decisions are here.

## 1. What should the start animation do when the system asks for less motion?

**Decision:** a soft pulse (Roel, 2026-12-07). In Firefox the animation stood still because Windows "Animation effects" is off on Roel's PC, and a cached start there took 248 to 262 ms, so it was on screen about 160 ms.

**Alternatives**
- **Soft pulse under reduce motion (chosen):** the spoon stays still, the "Preparing..." text fades slowly in and out (opacity only). A few lines of CSS.
- No code change: works as designed; to see it move, turn Animation effects on in Windows. Showing it longer would slow every start, against the 0.5 s start target.
- Always stir, ignoring the system setting: not advised, people who get dizzy from motion turn that setting on.

**Why:** the pulse changes only opacity, which runs off the main thread (busy at start). The faintest opacity is 0.55: 0.5 gave 4.52:1 contrast, on the 4.5:1 limit; 0.55 gives 5.16:1 (WCAG formula, 2026-12-07). **Undo:** a few lines of CSS.

## 2. How are the app pages laid out on a wide screen?

**Decision:** a centred column of at most 640 px for every app page; text stays left-aligned (Roel, 2026-12-07).

**Alternatives**
- **Centred column, all pages (chosen):** a phone looks the same as now; later pages such as recipes get the same readable width.
- Centre only the About block: Start times and Not found stay on the left.
- Centre the text too: the label and value columns lose their straight left edge.

**Why:** one readable width for all pages. **Undo:** easy.

**Replaced by** [record 1 of Wide layout](20261218-wide-layout.md#1-which-screens-get-a-wide-layout) (2026-12-18) and [records 6](20261218-wide-layout.md#6-how-does-the-admin-ingredients-page-use-a-wide-screen) to [8](20261218-wide-layout.md#8-how-does-the-admin-people-page-use-a-wide-screen): the recipe page, cooking mode, Home, Find and the admin pages are up to 72rem wide from 840 x 480 px; others keep the 640 px column.

## 3. How big may the first download be?

**Decision:** 2900 KiB, compressed, over all the app's files (Roel, 2026-12-07). The first idea was 2 MB, but the empty .NET 10 template alone is over it.

**Alternatives**
- **2900 KiB with language data (chosen):** Dutch formats and local times work; about 5% of room above the app's 2762 KiB.
- **No time zone data, 2696 KiB:** local time shows UTC.
- **No language data, 1685 KiB:** under 2 MB, but the app sets language and Dutch formats itself, and "é" sorts after "z".
- **Report only:** never fails.
- Not possible: the strongest trimming (2666 KiB) does not start.

**Why:** the budget catches growth, such as a heavy library at start. **Undo:** one number.

**Replaced by** [record 4](#4-how-does-the-app-reach-a-fast-cached-start) (2026-12-07): partial AOT and no .NET language data; 2369 KiB in CI, so 2900 KiB stayed.

**Replaced by** [record 12](#12-may-the-download-budget-go-up-for-the-week-plan) (2026-12-15): 3000 KiB.

**Replaced by** [record 23](#23-is-nets-time-zone-data-dropped-from-the-client) (2026-12-22), in part: the browser names the local day.

## 4. How does the app reach a fast cached start?

**Decision:** partial AOT and no .NET language data; the app sets the Dutch and English formats itself (Roel, 2026-12-07; alternatives from the note).

**Alternatives**
- **Partial AOT (chosen).**
- **No AOT:** cached start about 715 ms, first download 2764 KiB (Zenfone).
- **Full AOT:** 606 against 540 ms for partial: its 14 MB of WebAssembly take about 95 ms longer to load.

**Why:** a cached start of about 535 ms and a first download of 2363 KiB. Roel prefers a fast cached start; the start animation covers a slow first download. Costs: accent sorting follows character codes and .NET cannot remove accents in the browser (its own functions can); the start list must be recorded again after bigger changes (a stale list is slower, not wrong); the recorder uses an AOT profiler that Microsoft does not document for apps. **Undo:** full AOT or no AOT still work.

**Replaces** [record 3](#3-how-big-may-the-first-download-be).

## 5. Is the start fast enough to keep Blazor?

**Decision:** yes. The target is met within the measurement noise, so the frontend choice (Blazor WebAssembly) is not revisited (Roel, 2026-12-07; alternatives from the design question).

**Alternatives**
- **Met within the noise (chosen).**
- **Measure more first:** 10 more cached starts on the Pixel, then decide on their median.
- **Missed, revisit the frontend:** as the skeleton note's rule says, compare with a JavaScript frontend before building features: a lot of work for a 5 ms miss.

**Why:** after tuning, the Pixel 9 Pro gave a median of 505 ms for 5 cached starts (installed app, closing and opening it), against 799 ms before and a target under 500 ms. The same build varies by 20 to 30 ms between batches on the Zenfone. ⚠️ UNCERTAIN: the Pixel 9 Pro is a fast phone, so a pass there says nothing about a slower device (requires human review).

## 6. Should every PR have a start-time check?

**Decision:** yes, once a PR leaves draft and again on pushes after that. It fails when the PR's median cached start is over 10% slower than main's (Roel, 2026-12-07, to save Actions minutes; alternatives from the design question and the note).

**Alternatives**
- **When a PR is ready (chosen):** about 70 minutes a month.
- **Only with a label:** cheapest, but someone must remember it.
- **Every push, 3 starts:** about 4.5 minutes a push, noisier: catches only a 20% slowdown.
- **Inside the build job:** noise turns the build red; a rerun repeats it.

**Why:** both builds are measured on the same runner, in turns, so noise stays low; an absolute limit would be flaky on shared runners. A red check is Roel's call, not a block. **Undo:** easy.

**Replaced by** [record 8 of Delivery and CI](20261206-delivery-and-ci.md#8-how-much-ci-should-run) (2026-12-08): the start-time check runs only when a PR gets the label "start-time".

## 7. Which colour is the spiral in the start animation?

**Decision:** option A, spaghetti yellow (Roel, 2026-12-09, from a mockup). The spiral had turned blue when the app got its blue palette on 2026-12-07.

**Alternatives**
- **A. Spaghetti yellow (chosen):** pale pasta yellow at 90% strength; 3.9:1 contrast on the sauce, clear in both themes.
- B. Golden yellow: deeper yellow at 90% strength; 3.5:1 on the sauce.
- C. As before 7 Dec: the old colour exactly, at 70% strength; shows coral orange, not yellow; 2.0:1 on the sauce.

**Why:** Roel wanted it "yellow again", like food. At 70% strength a yellow mixes with the sauce into ochre. A test now fails if a palette change dims the spiral. **Undo:** easy.

**Replaced by** [record 9](#9-should-the-spiral-change-to-golden-yellow) (2026-12-11): the spiral is golden yellow (option B of this record).

## 8. What was wrong with the ingredient list that Roel checked?

**Decision:** nothing in the data. Roel meant the middle field of the check list, not the aisle column. The list stays; only the wording of the check list changed (Roel, 2026-12-09).

**Alternatives**
- **The check list's middle field (chosen):** "Allergens" in "chorizo, allergens, ..." had been read as a group. Clearer wording, so the allergen check can be done again.
- The aisle column: chorizo moves to meat; every row's aisle is checked against a web shop and fixed in a new migration. More work; the 14 aisles stay.
- The allergen values: keep only what the plain product always contains, in a new migration. Brand-specific allergens (soy and milk in chorizo, sesame in the bun) would go.
- A food-type column: a separate group per ingredient next to the aisle. It needs its own design, so the row goes to the ideas inbox.

**Why:** it was a misreading, so it needs no code. **Undo:** easy.

## 9. Should the spiral change to golden yellow?

**Decision:** yes, option B of [record 7](#7-which-colour-is-the-spiral-in-the-start-animation), golden yellow (Roel, 2026-12-11, from his bug row; the options are those of [record 7](#7-which-colour-is-the-spiral-in-the-start-animation)'s mockup).

**Alternatives**
- **B. Golden yellow (chosen):** deeper yellow (`#f2c14e`) at 90% strength; 3.5:1 on the sauce, above the test's 3:1 floor.
- A. Spaghetti yellow: pale pasta yellow, 3.9:1 on the sauce. Chosen on 2026-12-09.
- C. As before 7 Dec: coral orange at 70% strength; 2.0:1.

**Why:** Roel prefers the deeper yellow, and 3.5:1 still shows clearly on the sauce. **Undo:** easy.

**Replaces** [record 7](#7-which-colour-is-the-spiral-in-the-start-animation).

## 10. What should we do about the AOT start list that crashes the recipe page?

**Decision:** find the cause and work around it, and add a check to the recorder (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Find it, work around it, add the check (chosen):** the recording taps a recipe card, and the recorder refuses a list that crashes the page.
- Only the check: the old list stays and gets staler as `main` moves on.
- Leave it.

**Why:** a stale list costs start time. **Undo:** easy, put the old list back.

## 11. Should the fresh AOT start list go in, if it is over the download budget?

**Decision:** decide from the Zenfone numbers (Roel, 2026-12-14, from the autopilot question). They gave no gain, so the old list stays.

**Alternatives**
- **Measure on the Zenfone, then decide (chosen):** new list 541 ms against 562 ms for the old list (A B B A, 5 starts each, inside the spread); first download 3,049 KiB against 2,850 KiB, over the 2,900 KiB budget.
- Keep the old list without measuring.
- Use the new list and raise the budget to 3,100 KiB.

**Why:** no measured gain, and the budget would break. **Undo:** easy: record again, then change the budget in `check-download-size.sh`, its test and the docs.

## 12. May the download budget go up for the week plan?

**Decision:** yes, to 3000 KiB (Roel, 2026-12-15, from the autopilot question). The week plan took the download to 2904.8 KiB in CI.

**Alternatives**
- **3000 KiB (chosen):** room for the week plan, the swaps and the barcode scan, which together come to about 2945 to 2950 KiB (a sum of their own measures, not measured together).
- 2950 KiB: tighter, with little room left for the freezer reminders.
- Cut the week plan to fit under 2900 KiB: loses the freezer ticks and the "For tomorrow" line.

**Why:** the growth is features Roel asked for, not a library loaded by accident. The budget still fails the build on growth. **Undo:** one number, its test and the docs.

**Replaces** [record 3](#3-how-big-may-the-first-download-be).

**Replaced by** [record 13](#13-may-the-download-budget-go-up-for-the-admin-ingredients-page) (2026-12-18): 3020 KiB.

## 13. May the download budget go up for the admin ingredients page?

**Decision:** yes, to 3020 KiB (Roel, 2026-12-18, from the autopilot question). The page, its texts and its wire types add about 17 KiB: CI measured 3006.8 KiB for the branch and 2990.8 KiB for `main`.

**Alternatives**
- **3020 KiB (chosen):** about the same room under the budget as `main` has (about 10 KiB).
- 3050 KiB: more room before the next feature, a looser check.
- Keep 3000 KiB and cut part of the page: the saving was not measured.

**Why:** the growth is a feature Roel asked for. The budget still fails the build on growth. **Undo:** one number, its test and the docs.

**Replaces** [record 12](#12-may-the-download-budget-go-up-for-the-week-plan).

**Replaced by** [record 14](#14-may-the-download-budget-go-up-for-the-nutrition-block) (2026-12-18): 3050 KiB.

## 14. May the download budget go up for the nutrition block?

**Decision:** yes, to 3050 KiB (Roel, 2026-12-18, from the autopilot question). The block, the admin's NEVO search and their wire types add about 8 to 10 KiB: local publishes gave 3011.9 KiB for `main` and 3019.5 to 3021.5 KiB for the branch.

**Alternatives**
- **3050 KiB (chosen):** more room before the next feature, a looser check.
- 3040 KiB: about 19 KiB of room over the branch (record 13 gave about 13).
- Keep 3020 KiB and drop the admin's NEVO search: about 1 KiB, not measured, and it may not hold after a rebuild.

**Why:** the growth is a feature Roel asked for, and a rebuild moves the size by 1 to 2 KiB. **Undo:** one number, its test and the docs.

**Replaces** [record 13](#13-may-the-download-budget-go-up-for-the-admin-ingredients-page).

**Replaced by** [record 20](#20-may-the-download-budget-go-up-for-new-recipes-offline) (2026-12-22): 3100 KiB.

## 15. What if the fixed tool's new start list is over the budget?

**Decision:** fix the recording tool, then decide from the Zenfone numbers, as in [record 11](#11-should-the-fresh-aot-start-list-go-in-if-it-is-over-the-download-budget) (Roel, 2026-12-19, from the autopilot question). Measured the same day: no gain, so the old list stays.

**Alternatives**
- **Fix the tool, decide by the Zenfone (chosen):** old list 641 ms, new list 593 ms (3 batches of A B B A, 5 starts a run), against a spread of 72 to 83 ms; first download 3,022.5 against 3,212.5 KiB (budget 3,050).
- Fix the tool and keep the old list without measuring.
- Use the new list and raise the budget.

**Why:** the gain is inside the spread and the budget would break. **Undo:** easy: record again and measure.

## 16. How does main get back under the download budget?

**Decision:** a size cut in the client, not a higher budget (Roel, 2026-12-21, from a note line).

**Alternatives**
- **Size cut (chosen):** `RSipeJsonContext` defaults to `Metadata`, the 4 written types keep `Default`, 3039.3 KiB local at `ef5ed142` against `main`'s 3045.9.
- Raise the budget: rejected, the budget should keep failing on growth ([record 14](#14-may-the-download-budget-go-up-for-the-nutrition-block)).

**Why:** CI on `main` measured 3051.0 KiB against the 3050 KiB budget, so the deploy was skipped; a local publish counts about 5 KiB less than CI, so the branch had passed locally. **Undo:** the mode attributes in `RSipeJsonContext.cs`.

## 17. How do the client's CSS and JS ship without their comments?

**Decision:** strip the comments at publish with a small Node script, hooked into the client's build (Roel, 2026-12-21, from his note).

**Alternatives**
- **Strip at publish (chosen):** `.github/scripts/strip-comments.mjs` removes only comments, never code or strings; the publish ships the stripped copies from `obj/strip-comments`, so the `.br` copies and the service worker's hashes come from them. Development keeps the readable files.
- Minify fully (whitespace, names): smaller still, but the shipped code differs from the source, which makes debugging harder.
- Raise the budget: rejected, the budget should keep failing on growth ([record 14](#14-may-the-download-budget-go-up-for-the-nutrition-block)).

**Why:** the first download sat at the 3050 KiB budget edge and the offline and top-bar work add more. **Undo:** remove the target from `RSipe.Client.csproj`; nothing stored changes.

## 18. Is the run-to-run drift of the publish size looked into?

**Decision:** yes, as research in an ask item (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Research in an ask item (chosen):** publish one commit twice into empty folders and diff the files.
- Leave it: the 3043 KiB trigger for a full CI run covers the risk.

**Why:** PR 163 and PR 164 both met the budget edge. **Undo:** n/a.

## 19. Do the removed code comments go back into the source?

**Decision:** yes, restore them in the seven JS and CSS files they were taken from on 2026-12-21 to fit the download budget (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Yes, restore them (chosen):** the source explains itself again; comments that no longer match the code are fixed.
- No, keep them out: the pick of 2026-12-21 stands, and the files stay without them.

**Why:** the publish now strips comments by itself ([record 17](#17-how-do-the-clients-css-and-js-ship-without-their-comments)), so the shipped size no longer depends on them. **Undo:** easy, remove the comments again.

## 20. May the download budget go up for new recipes offline?

**Decision:** yes, to 3100 KiB (Roel, 2026-12-22, from the autopilot question). Device drafts and the outbox add about 56 KiB: local publishes gave 3016.1 KiB for `main` and 3072.2 KiB for the branch, and CI counts about 5 KiB more.

**Alternatives**
- **3100 KiB (chosen):** about 23 KiB of room over CI, so the next offline parts have some.
- 3085 KiB: about 8 KiB of room, a stricter check.
- Cut size first: the gain is not known, and getting all of it back is unlikely.
- Load the offline code after the start: a redesign, its gain not measured, and the unsent recipes are read at the start.

**Why:** the growth is a new feature Roel asked for. The budget still fails the build on growth. **Undo:** one number, its test and the docs.

**Replaces** [record 14](#14-may-the-download-budget-go-up-for-the-nutrition-block).
**Replaced by** [record 22](#22-may-the-download-budget-go-up-for-offline-edits) (2026-12-22): 3150 KiB.

## 21. Are the two slow queries and the late first calls fixed?

**Decision:** yes, points 11, 18 and 19 of the speed review (Roel, 2026-12-22, from a note line).

**Alternatives**
- **Fix them (chosen):** no or low risk, small changes: the ingredient list query, the text search over translations, and pages that call the server before their first screen.
- Leave them: the queries grow slower with more recipes and typed ingredients.

**Why:** with 2000 recipes the ingredient list took over 100 ms ([Search speed](../features/search-speed.md#ingredient-list-and-translated-names-22-dec-2026)). **Undo:** easy, no migration.

## 22. May the download budget go up for offline edits?

**Decision:** yes, to 3150 KiB (Claude's pick under Roel's rule of 2026-12-22 not to ask about the size budget). Offline edits, the conflict choice and the kept photo add 13.5 KiB: local publishes gave 3081.4 KiB for `main` and 3094.9 KiB for the branch, and CI counts about 5 KiB more.

**Alternatives**
- **3150 KiB (chosen):** about 50 KiB of room over CI.
- Keep 3100 KiB: CI would sit on the limit, and the next change would fail it.
- Cut size first: the gain is not known.

**Why:** the growth is a feature Roel asked for. The budget still fails the build on growth. **Undo:** one number, its test and the docs.

**Replaces** [record 20](#20-may-the-download-budget-go-up-for-new-recipes-offline).

## 23. Is .NET's time zone data dropped from the client?

**Decision:** yes, and the browser names the local day (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Drop it (chosen):** 71.5 KiB less for every first visit (local publishes, 2026-12-22).
- Keep it: local time works in .NET itself, for two lines on the People page.

**Why:** [record 3](#3-how-big-may-the-first-download-be) turned this down because local time would show UTC; asking the browser solves that. **Undo:** one setting.

**Replaces** [record 3](#3-how-big-may-the-first-download-be), in part.
