# Look, language and install

Source: the design questions and notes of the features "Install page", "Light mode", "Finish Dutch and English interface", "PDF export via print layout", "Dish photo and box photo", "Navigation: back button everywhere", "Editor top row: Import beside the title", "Editor: step spacing, Delete in the top row, ingredient synonyms", "Print layout: steps beside the ingredients, tighter spacing", "Settings page: language and theme", "App logo", "Bug list 2026-12-13" and "My recipes and Find recipes", 2026-12-07 to 2026-12-14. Only Roel's decisions are here.

## Install page

### 1. When does the install page go live?

**Decision:** as soon as it is built (Roel, 2026-12-07). The page says RSipe is still being built and is invite-only.

**Alternatives:** not recorded, to fill in with Roel. The note lists nothing as rejected.

**Why:** family and the iPhone tester can then install the early app and try the steps. **Undo:** not recorded.

### 2. Should the page also download the app in the background?

**Decision:** yes (Roel, 2026-12-07: "Pre-download is part of this piece"). Not on iPhone and iPad, and not when the phone has Data Saver on. Who chose those two exceptions is not recorded: they are in the design's scope.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the app downloads itself on its first start (2762 KiB on the main version at the time); the page can do it earlier. **Undo:** not recorded.

## Light mode

### 3. How does someone pick light mode?

**Decision:** three choices, "Same as device", "Light" and "Dark", with "Same as device" as the default, kept per device (Roel, 2026-12-08): "Dark/Light/Same as device (phone or computer) and the same as device should be the default (dark in my case)." This replaces the plan's "dark by default".

**Alternatives**
- **Dark / light / same as device (chosen):** "Same as device" follows the phone or computer and changes with it. Needs a small menu instead of a one-tap button.
- Dark/light switch (the recommended option): dark until you pick light, the phone's own setting is ignored. Simplest, but a phone set to light never gets light by itself.
- Follow the phone only: no switch. Most phones in light mode would get light by default, against "dark stays the default".

**Why:** Roel's answer. **Undo:** cheap; the default and the choices are in one small piece of code.

### 4. Where does the theme choice go?

**Decision:** in the top bar, at the left, for now (Roel, 2026-12-08): "Go with your suggestion for now, but later I want to move it to a Settings page." The plan got a later item for the Settings page. The button opens a small menu.

**Alternatives**
- **Top bar, left (chosen, for now):** a sun or moon button (44 px). One tap, on every screen, also before login exists.
- On "About this version": calmer, but hard to find. The build would wait for the recipes work.
- On the account page: the page only exists once login is on, so nobody could use light mode until then.

**Why:** it works on every screen right away. **Undo:** cheap; the move to a Settings page is already planned. The move is record 57.

### 5. Which pages get light mode?

**Decision:** the app only. The install page and the "service down" page stay dark (Roel, 2026-12-08). The down page's security rules block what it needs to read the choice, and its new palette was already a later follow-up (Roel, 2026-12-07).

**Alternatives**
- **The app only (chosen):** people see the install page once, before they could choose.
- The app and the install page: more work. Its colours move to a shared palette, and four install views are tested in both modes.

**Why:** less work for a page people see once. **Undo:** possible, at the cost of that extra work.

### 6. Which light colours does the app use?

**Decision:** the colours as drawn in the mockup (Roel, 2026-12-08): "I can't see it right now but you can continue and I'll do some steering later. So, approve as drawn." Roel may still change them after he has looked.

**Alternatives** (every text pair at least 4.5:1, computed)
- **Approve as drawn (chosen):** light grey background, slightly lighter grey bars and cards, no bright white. The build computes every pair again and runs the accessibility check on every screen in light mode.
- Lighter background: closer to white. Still passes: accent 5.7:1, muted text 6.1:1.
- Darker grey background: softer, less glare. Still passes: accent 4.9:1, muted text 5.4:1.

**Why:** Roel asked for the same blue accent and no bright white (2026-12-07). The normal blue is only 2.4:1 on a light background, so text and buttons use a darker shade of it. **Undo:** cheap; the colours are one block and a test checks every pair.

## Language

### 7. Which language does the app pick?

**Decision:** the same rule as the install page: the first Dutch or English entry in the browser's language list decides, and no match gives English (from Roel's brief, 2026-12-07). A browser set to German first and Dutch second gets Dutch in both. Only people with another language first see a change.

**Alternatives:** not recorded, to fill in with Roel. The note names only the old rule (the browser's first language only), and says a manual language switch is not in the plan.

**Why:** the install page and the app could give different languages for the same browser. **Undo:** cheap; a few lines of code. Someone can now pick a language that differs from the browser's: record 58.

### 8. How is the language rule proven, and how much may the tests cost in CI?

**Decision:** a small automatic test of the rule runs in the existing build job, with no new job and no extra installs (Roel, 2026-12-08): "be sure to keep the running time of the GitHub Actions pipeline down. Don't make it balloon, I'm on a free plan". The pull request names the build job's time before and after.

**Alternatives**
- **Automatic test in CI (chosen):** 9 language cases run by a small Node test after the main tests, plus one run in Edge and Firefox. A later change to the rule fails CI. It is the first JavaScript test in CI.
- Local run only: only the Edge and Firefox run, once. No new CI step, but a later change to the rule is not caught.
- Shared case list: as the Node test, and the install page's test reads the same list. More change: that test moves its cases to a shared file.

**Why:** a lasting test catches later changes. The same CI-time rule is in the project README, Settled. **Undo:** cheap.

### 9. Which text files must have a Dutch version?

**Decision:** every English text file under the source folder must have a Dutch partner with the same keys, and the other way round (Roel, 2026-12-08). A missing Dutch text then fails a test, instead of quietly showing English.

**Alternatives**
- **Every pair (chosen):** a later file, for example for login mails, is checked without a test change. About the same code.
- Only the main texts: only the one main pair, as the note asked. A new text file needs its own line in the test.

**Why:** it covers later files for free. **Undo:** cheap.

### 57. Where does the way to the Settings page go, now that the theme button leaves the top bar? (a later decision on 4)

**Decision:** the account page only: a "Settings" card next to Food rules (Roel, 2026-12-13, from the autopilot question). The theme button leaves the top bar, and the top bar's left column stays empty. Source: the feature "Settings page: language and theme", from the plan's bug rows of 8 and 10 Dec.

**Alternatives**
- **Account page only (chosen):** a calmer top bar. Signed-out people can't change the language or the theme.
- A gear button in the top bar's left spot (recommended): on every screen, also signed out, so someone on the sign-in screen can switch to Dutch.
- Both: two ways to the same page.

**Why:** Roel's pick: a calmer top bar. **Undo:** cheap; a link in the top bar can be added later.

### 58. Which language choices does the page offer? (a later decision on 7)

**Decision:** "Same as device", "Nederlands" and "English", with "Same as device" (the rule of record 7) as the default (Roel, 2026-12-13, from the autopilot question). The two language names always show in their own language. Source: the feature "Settings page: language and theme".

**Alternatives**
- **Same as device, Nederlands, English (chosen, recommended):** the same shape as the theme choice, and someone can go back to following the browser.
- Only Nederlands and English, the first one checked from the browser: simpler, but the app stops following the browser once someone picks.

**Why:** the same shape as the theme choice. **Undo:** cheap.

### 59. Where is the language choice kept?

**Decision:** per device, in the browser, like the theme (Roel, 2026-12-13, from the autopilot question). Source: the feature "Settings page: language and theme".

**Alternatives**
- **Per device (chosen, recommended):** needs no server or database change. A second phone gets its own choice.
- Per account: saved with the member on the server, so every device follows after sign-in. It needs a database column, an API call and a rule for signed-out screens.

**Why:** the same as the theme (record 3), and no server change. **Undo:** a per-account choice can be added later, with a migration.

### 60. What happens when a language change restarts the app while a recipe is not saved yet?

**Decision:** the app always restarts at once, with no question first (Roel, 2026-12-13, from the autopilot question). A recipe that is open in the editor and not saved is lost. The page says "The app restarts when you change the language." above the choices. Source: the feature "Settings page: language and theme".

**Alternatives**
- **Always restart at once (chosen):** the simplest. Someone who changes the language halfway through typing a recipe loses what they typed.
- Ask first when a recipe is not saved (recommended): no loss, one more screen to build.
- Switch without a restart: every page follows at once. Not the standard route for Blazor WebAssembly, and more code and tests.

**Why:** the simplest, for a rare action. **Undo:** cheap; the question can be added in front of the restart later.

## Printing

### 10. How does a printed recipe look?

**Decision:** layout B, ingredients in a narrow column beside the steps, as in a cookbook (Roel, 2026-12-08). He chose it against the recommended layout A, on one condition: the design must handle Firefox's column behaviour over a page break and the empty left strip on page 2 of a long recipe, and a print check must prove both.

**Alternatives** (both fit a usual recipe of 14 ingredient lines and 8 steps on one A4 page)
- **B: ingredients beside steps (chosen):** Firefox prints side-by-side columns less reliably over a page break (it can leave a gap), and page 2 of a long recipe has an empty left strip.
- A: one column (recommended): name and details, then ingredients in two narrow columns, then the steps at full width. Prints the same in Chrome, Firefox and Safari, and a long recipe runs onto page 2 with no empty strip.

**Why:** Roel's choice; the checks from his condition were built. **Undo:** cheap; a rewrite of the print rules only, not of the app.

### 11. What does the Print button look like?

**Decision:** a round printer icon (44 px) next to Edit, named "Print" or "Afdrukken" for screen readers and as a tooltip (Roel, 2026-12-08). It shows for every member and opens the print dialog, where "Save as PDF" is one of the choices.

**Alternatives**
- **Printer icon next to Edit (chosen):** fits the top row in both languages.
- Text button next to Edit: clearest label, but in Dutch the Edit button drops to a second line on a phone.
- Text button under the steps: a wide "Print or save as PDF" button. Room for a clear label, but people find it only after scrolling past the steps.

**Why:** on a 390 px phone the top row has about 358 px; Dutch text buttons need about 394 px (estimated, not measured). **Undo:** cheap.

Later: Print is a row of the More menu ([record 65](#65-how-does-the-recipe-pages-top-row-fit-share-print-and-pin-a-later-decision-on-11-and-39)).

### 12. What happens in the iPhone or iPad Home Screen app, where printing does nothing?

**Decision:** the button stays. If no print starts within a second, the page says printing does not work in the app yet and to open RSipe in Safari to print (Roel, 2026-12-08). When Apple fixes iOS, the notice stops by itself.

**Alternatives**
- **Notice if no print starts (chosen):** shown only in an iPhone or iPad Home Screen app. Heals itself when Apple fixes iOS.
- Hide the button in that app: it stays hidden after Apple fixes iOS, until the code changes.
- Server-made PDF in this feature: iPhone app users get a PDF too, but it is much bigger (a PDF library or a headless browser on the server).
- Leave it: simplest, but a silent failure.

**Why:** on iOS 27 print does nothing in a Home Screen app (Apple's open bug report WebKit 327504, open since 13 Oct 2026: no print sheet, no error). Safari on the iPhone still prints. The plan said: if iPhone users report this, add a server-made PDF later. Roel has no Apple device, so the iPhone check is in the Apple device checks file. **Undo:** cheap.

### 51. Where do the steps go on a printed recipe, when they run past the end of the ingredient list? (a later decision on 10)

**Decision:** beside the ingredients, never under them (Roel, 2026-12-12, from a note line). On a page without the ingredient list, the steps use the full width, as the condition of record 10 about the empty left strip on page 2 asks. Source: the feature "Print layout: steps beside the ingredients, tighter spacing".

**Alternatives** (not asked this time: the two others are the layouts of record 10)
- **Steps beside the list, full width on a page without it (chosen):** the page reads as one layout. On a long recipe, page 2 uses the full width again once the list has ended.
- Steps drop under the list at full width (layout B as first built): the long steps get wide lines, but the page reads as two layouts.
- One column (layout A of record 10): prints the same everywhere, but the ingredients take much of the page.

**Why:** Roel's note: "the steps showing under the ingredients if there are more steps than ingredients" is not wanted. **Undo:** cheap, one rule in the print stylesheet.

### 52. How big is the text on a printed recipe, and how tight is the spacing? (a later decision on 10)

**Decision:** 10 pt text, tighter spacing between lines and steps, and 10 mm page margins, as in the pictures Roel was shown (Roel, 2026-12-13, from the autopilot question). Source: the feature "Print layout: steps beside the ingredients, tighter spacing".

**Alternatives**
- **10 pt, as shown (chosen, recommended):** the usual size for a printed recipe. A recipe of 12 ingredients and 20 steps fits one page, and no test recipe gets more pages than before.
- Keep 11 pt: easier to read from a distance while cooking, but fewer long recipes fit one page (not measured).
- 9 pt: even more fits, but it is harder to read on the counter (not measured).

**Why:** Roel's choice from the before and after pictures; his note asked for more use of the page. **Undo:** cheap, the print stylesheet only.

## Photos

### 13. Where does the server keep the photos?

**Decision:** in a folder on the server's disk, with a row per photo in the database (Roel, 2026-12-10, against the recommended option). The folder sits inside the app's data folder, so the app's sandbox needs no change.

**Alternatives**
- **In a folder on disk (chosen):** the database stays small. The backup scripts, the copy before each migration and the restore steps must take the photo folder too, with steps for Roel on the VPS and the home server, and a clean-up for files whose recipe is gone.
- In the database (recommended): a photo table with the picture bytes. Backups and restore keep working as they are, with no server steps. The database grows by at most 900 KiB per photo, and every copy (30 on the home server, up to 5 on the VPS) holds all photos.

**Why:** Roel's choice; the plan already said "on disk". **Undo:** not recorded.

### 14. Where do photos show?

**Decision:** on the recipe page, on the list cards (also in search results) and on the shared page, not on the printed page (Roel, 2026-12-10). The shared link's chat preview uses the photo (already in the plan).

**Alternatives** (Roel could pick every place)
- **Recipe page (chosen):** at the top, under the title, at full column width.
- **List cards (chosen):** a small square on each card. The browser uploads a small second version for it, which makes the build bigger.
- **Shared page (chosen):** at the top of the read-only page, as well as in the chat preview.
- Printed page (not chosen): the print layout is dark ink on white to save ink, and a photo costs a lot of ink.

**Why:** Roel's choice. **Undo:** cheap; each place can be added or removed on its own, and photos on the print page can be added later.

### 15. Is the box photo built now, together with the dish photo?

**Decision:** yes, both now (Roel, 2026-12-10). The box photo field only shows for a product recipe. A product recipe's card shows the box photo; its page shows both.

**Alternatives**
- **Both now (chosen):** same table and upload, with a kind. Small extra effort.
- Dish photo only: the box photo stays in the plan as its own row for later, for example with the barcode scan. Less to build now.

**Why:** small extra effort, same code. **Undo:** cheap.

## Navigation

Source: the feature "Navigation: back button everywhere", 2026-12-10 to 2026-12-12. Records 36 and 39 are from rows of the plan's bug list (the options are the wish and the app as built); 37 is from the autopilot question, and 38 and 40 join a bug list row with the answer to the autopilot question; 43 is from Roel's wish for short button words, handed to the pull request as a change request (the options are the wish and the app as built).

### 36. How does someone go back?

**Decision:** a back button on every page that goes back (Roel, 2026-12-11).

**Alternatives**
- **A back button everywhere (chosen):** "Cancel" and "Back" stop being plain text.
- Plain text links (as built): "Cancel" and "Back" as underlined text, and an underlined "‹ Recipes" on other pages.

**Why:** Roel's choice; a button is easier to see and tap. **Undo:** cheap, the app only.

### 37. What does the back button look like?

**Decision:** a rounded button with a chevron and a word, such as "‹ Recipes" or "‹ Back" (Roel, 2026-12-12). The words are short: see record 43.

**Alternatives**
- **A button with a chevron and a word (chosen):** the word says where the button goes. On a small phone it is too wide for some title and page count together, so the page count wraps to the next line first.
- A round button with only a chevron, the same kind as Share and Print (recommended): small enough to put the title beside it. A screen reader says where it goes.

**Update, 2026-12-12:** the page count no longer sits in the row (see record 48).

**Why:** the word says where the button goes, also for a first-time user. **Undo:** cheap, the app only.

### 38. Where does the page title go?

**Decision:** in the same row as the back button, on every page whose title sits right under it; the recipe page and cooking mode keep their title lower down (Roel, 2026-12-11 for New recipe, 2026-12-12 for the other pages).

**Alternatives**
- **Every such page (chosen, recommended):** the editor's three pages, Your account, Food rules, People, About, Shopping list, Import, a contributed variation, Delete account, Start times and Not found.
- Only the editor's three pages: the other pages keep the title on its own row.
- Only New recipe page 1: every other page keeps the title on its own row.

**Update, 2026-12-12:** the title is in the middle of the row, not at its left (see record 47).

**Why:** it saves a row on every page, and every page looks the same. **Undo:** cheap, the app only.

### 39. What does the top bar do when tapped?

**Decision:** "RSipe" in the top bar opens the start screen from every page (Roel, 2026-12-10, asked again 2026-12-11).

**Alternatives**
- **The logo "RSipe" as a link (chosen):** one tap home from anywhere.
- Nothing (as built).
- The whole bar as a link: the bar also holds the theme, shopping list and account buttons, which need their own taps.

**Why:** one tap home from anywhere, without taking the other buttons' taps. **Undo:** cheap, the app only.

### 40. Where does "Loading…" show?

**Decision:** in the middle of the free space under the page's top row, on every page that shows it (Roel, 2026-12-11 for the wish, 2026-12-12 for the place).

**Alternatives**
- **The middle of the free space (chosen, recommended):** left to right and top to bottom, near where "Preparing…" shows when the app starts.
- Centred left to right only, just under the top row: nothing moves far when the page fills in.
- At the top left (as built).

**Why:** it reads as the page loading, like "Preparing…" when the app starts. **Undo:** cheap, the app only.

### 43. Which words go on the back buttons? (a later decision on 37)

**Decision:** the shorter word wherever it is still true (Roel, 2026-12-12).

**Alternatives**
- **Short words (chosen):** "Back" on editor page 1, "Account" on Food rules, People and About, "New" on Import, Dutch "Wijzig" for Edit; Delete account keeps "Cancel", which says what happens. More room on a small phone, but page 1's "Back" still drops what was typed, as "Cancel" said; at 360 px in Dutch, Edit still wraps by half a pixel (measured 2026-12-12).
- The longer words as built ("Cancel", "Your account", "New recipe", "Bewerken"): a little clearer, but wider.

**Why:** Roel prefers short button labels in English and Dutch. **Undo:** cheap, the app only.

The recipe page's Edit button is an icon with the name "Bewerken" in Dutch: see [record 39 of cooking and using recipes](20261208-cooking-and-using-recipes.md#39-how-does-the-recipe-pages-top-row-fit-the-pin-button).

### 47. Where does the page title sit in the top row? (a later decision on 38)

**Decision:** in the middle of the page, on every page with a back button and a title in its top row (Roel, 2026-12-12, from the autopilot question). Source: the feature "Editor top row: Import beside the title".

**Alternatives**
- **Centred on every such page (chosen, recommended):** the title's text is centred between two equal sides, so a button at the end keeps it in the middle. How a title too wide for those sides sits is in [Navigation](../features/navigation.md#the-back-button).
- Centred on the editor's pages only: the other pages keep the title left, so the pages differ.
- Left, beside the back button (as built): it takes the free space and does not look centred.

**Why:** the title looks centred, and every page keeps the same row (record 38). **Undo:** cheap, the app only.

### 48. Where does the editor's page count go?

**Decision:** above the bottom button, on all three editor pages: above Next on pages 1 and 2, above Publish or Save on page 3 (Roel, 2026-12-12, from the autopilot question). Source: the feature "Editor top row: Import beside the title".

**Alternatives**
- **Above the bottom button on every page (chosen):** the top row is the same on every page and the count still shows on all three.
- Only on the pages without Import, at the end of the top row (recommended): the count stays where it was, but the rows of page 1 and pages 2 and 3 differ.
- No count at all: the shortest, but a member no longer sees how far the editor goes.

**Why:** the top row stays the same on every page. **Undo:** cheap, the app only.

### 54. What does the Delete button in the top row look like?

**Decision:** a round bin icon button in the danger colour, read out as "Delete recipe" (Roel, 2026-12-13, from the autopilot question). It sits at the end of the top row of a saved recipe's first page, where Import sits on a new recipe. Source: the feature "Editor: step spacing, Delete in the top row, ingredient synonyms", from Roel's bug row of 13 Dec ("The Delete button should be in the spot of the Import button on new recipes").

**Alternatives**
- **A round bin icon button (chosen):** the Dutch title "Recept bewerken" stays on one line from 390 px; a bin is a known sign for delete.
- The word "Delete" / "Verwijderen" (recommended): the clearest, but "Recept bewerken" takes two lines at 360 to 412 px.
- "Delete" / "Wissen": the Dutch title is on one line only from 412 px.

**Why:** the title stays on one line on most phones. **Undo:** cheap, the app only.

### 55. Where does the question "Delete this recipe?" show?

**Decision:** in a dialog over the dimmed page, like Share (Roel, 2026-12-13, from the autopilot question). Source: the feature "Editor: step spacing, Delete in the top row, ingredient synonyms".

**Alternatives**
- **A dialog over the dimmed page (chosen):** nothing on the page moves, and the focus stays inside the dialog until it is answered.
- The same red notice right under the top row (recommended): reuses the old code, but the form moves down.

**Why:** the question stands apart from the form. **Undo:** cheap, the app only.

### 65. How does the recipe page's top row fit Share, Print and Pin? (a later decision on 11 and 39)

**Decision:** a round More button with three vertical dots opens a menu with Share, Print and Pin; Edit stays visible next to Back (Roel, 2026-12-13, from a line of the plan's Bugs and changes table). Source: the feature "Bug list 2026-12-13".

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the row held five buttons, and at 320 px Pin wrapped to a second line ([record 39](20261208-cooking-and-using-recipes.md#39-how-does-the-recipe-pages-top-row-fit-the-pin-button)). **Undo:** cheap: the four buttons come back in one client change.

### 66. How does a pinned recipe show on its page?

**Decision:** the menu row says "Unpin" with a filled pin, and a small filled pin follows the recipe's name in the heading (Roel, 2026-12-14, from the autopilot question). Source: the feature "Bug list 2026-12-13". The mark is not printed and has the accessible text "Pinned".

**Alternatives**
- **A mark by the name, as well as "Unpin" in the menu (chosen):** the state shows without opening the menu.
- Only in the menu, with "Unpin" and a filled pin, and nothing else on the page (recommended).

**Why:** once Pin is inside a closed menu, the button no longer shows the state. **Undo:** cheap: remove the mark.

### 72. Is the "Find recipes" button filled or outlined?

**Decision:** filled, as in the mockup (Roel, 2026-12-14, from a question with images of both). Source: the feature "My recipes and Find recipes".

**Alternatives**
- **Filled, as in the mockup (chosen):** a full-width primary button with a search icon under the list.
- Outlined, so "New" stays the one main action.

**Why:** Roel's pick from the mockup he liked. **Undo:** easy: one CSS class.

## Editor layout

Source: the feature "Editor: step spacing, Delete in the top row, ingredient synonyms", 2026-12-13.

### 56. How much space goes under an add button that a heading or a field follows?

**Decision:** 24 px (1.5 rem) everywhere in the editor (Roel, 2026-12-13, from the autopilot question). Source: the feature "Editor: step spacing, Delete in the top row, ingredient synonyms", from Roel's bug row of 13 Dec ("The spacing between Prep (Prep Step button) and the next header Cook is too small"). On page 3 the buttons touched what followed them (0 px); page 2 already had 24 px.

**Alternatives**
- **24 px (chosen, recommended):** the same as page 2's "Variations" today, so only page 3 changes.
- 32 px: more air, but page 2 grows too.

**Why:** one value the editor already uses. **Undo:** cheap, the app only.

## App logo

Source: the feature "App logo", 2026-12-14.

### 61. Which logo does RSipe use?

**Decision:** option 5, an R whose bowl is a spiral, near-black `#161616` on yellow `#F5C518`, as the app icon and as a mark beside the name "RSipe", with the PNGs drawn by a script in the repo (Roel, 2026-12-14, from a note line, "for now").

**Alternatives**
- **5. R lettermark with a spiral bowl on yellow (chosen):** `#161616` on `#F5C518` is 11.1:1.
- 1. Fusilli on blue: yellow `#F5C518` on blue `#1B5CC8` is 3.78:1.
- 2. Fusilli on near-black: 11.1:1, but the square merges with a dark card.
- 3. Fork with a spiral on blue: white on `#1B5CC8` is 6.16:1.
- 4. Pot with spiral steam on green: white on `#1E7B4F` is 5.25:1.

**Why:** Roel's pick from five concepts drawn on 2026-12-14; none uses orange or cream. The icon is also the favicon, the install page's icon, and the mark in the top bar, on the install page and on the shared recipe page. The app's accent stays blue. The script keeps a logo swap to one run. **Undo:** cheap: swap `tools/render-icons/logo.svg`, run the script, and use new file names (Chrome on Android fetches an icon again only at a new URL).
