# Search and filters

Source: the features "Search box and basic filters", "Home page filters", "Bug list 2026-12-13", "Bug list 2026-12-14", "Seen nearby: client and app code tidy", "Home page: own and others' recipes, two type rows", "Recipe list photo lookups", "Recipe list header and Draft filter", "Wording fixes from the wording review", "Maintenance pass 2026-12-22 evening" and "More tags and filters", 2026-12-08 to 2026-12-24. Only Roel's decisions are here.

## 1. What does the filter do about "My groups"?

**Decision:** leave it out now. The filter has Everyone, Mine and One cook. The Groups feature adds "My groups" once groups exist (Roel, 2026-12-08).

**Alternatives**
- **Leave it out now (chosen):** keeps the work at size S. The filter is not complete until Groups is built.
- Wait for Groups: hold the whole feature until the Groups row is designed and built. The filter ships complete, but later.
- Build groups here: add a minimal group table (name and members, no food rules) and "My groups". Grows the work from S to about M and overlaps the Groups row.

**Why:** at that time groups did not exist: the plan row "Groups" was Not started and the database had no group table. **Undo:** Groups adds the option later.

**Replaced by** [record 12 of Pins, sorting and views](20261213-pins-and-sorting.md#12-where-does-the-all--mine--others-filter-go) (2026-12-17), in part: "Mine" is a control above the list, not a filter.

## 2. Where do the filters show on the start screen?

**Decision:** a panel that opens under the search row, as drawn in the mockup (4 phone screens: search with results, panel open, chips for active filters, "No recipes match"). Not a separate page and not a pop-up window. Roel approved the mockup, 2026-12-08.

**Alternatives**
- **Panel under the search row (chosen):** the panel pushes the list down and the results show right below it. No pop-up and no focus trap (keyboard users stuck inside it).
- Filters on their own page: the Filters button opens a page with the same controls and a "Show n recipes" button back to the list.
- Pop-up window: rejected, as it needs a focus trap.

**Why:** the results show right under the filters. **Undo:** not applicable: replaced by [record 14](#14-how-do-the-filters-open).

**Replaced by** [record 14](#14-how-do-the-filters-open) (2026-12-15): a popover.

## 3. How is the typed text split into words?

**Decision:** the text is split into words of letters and digits, and every other character ends a word. So "kip, curry" and "kip,curry" both find kip and curry. A text with no words (for example "%%") is no search and lists everything. Case, accents, extra spaces, tabs and non-breaking spaces are ignored. Roel, 2026-12-09: trim punctuation, assume users slip, handle the cheap slips.

**Alternatives**
- **Split at every non-letter (chosen):** covers a slip with a space and a slip without one.
- Trim only the ends of each space-separated word: "kip," becomes "kip", but "kip,curry" (no space) stays one word, and that slip is common.
- Fuzzy matching, spelling correction, stemming: not added. Roel asked to be told before any such thing is built; they are listed for him in the note.

**Why:** each word is part of the typed text, so whatever the old search found, the new one still finds. **Undo:** cheap: one shared method.

**Replaced by** [record 26](#26-when-does-the-search-forgive-a-typo) (2026-12-24), in part: a spelling correction is added for a word that finds nothing.

## 4. How does the ingredient filter work?

**Decision:** the picker offers catalogue ingredients only. "Must have" means all the picked ingredients, and "leave out" means none of the picked ones. Words typed in the search box cover word matches. From Roel's plan text ("required or excluded with a picker"). Alternatives from Roel, 2026-12-18.

**Alternatives**
- **A catalogue picker (chosen).**
- **Only the search box:** less on screen, but no way to leave an ingredient out.

**Why:** not recorded. **Undo:** cheap: the client only.

## 5. Does the ready-in filter have one handle or two?

**Decision:** two handles, a shortest and a longest time (Roel, 2026-12-12, from the autopilot question of the feature "Home page filters").

**Alternatives**
- **Two handles (chosen):** "15 min to 45 min". It matches the "min-max range" in his bug row. It needs one new optional value in the API, and older apps keep working.
- One handle: "at most 45 min", the label as before. No API change.

**Why:** it matches the "min-max range" in his bug row. **Undo:** cheap: drop the second handle. The API value can stay unused.

## 6. How does the ready-in slider step?

**Decision:** growing steps: 5 minutes up to 1 hour, 15 minutes up to 2 hours, 30 minutes up to 4 hours, then hours, then days (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Growing steps (chosen):** short times stay easy to set. Stops can be odd numbers like 35 or 70 minutes.
- Only the times the recipes have: every move changes the result, but the stops are uneven.
- Even 5-minute steps: simple, but a 2-day recipe squeezes the first hour into a few pixels.

**Why:** short times stay easy to set when one long recipe is in the list. **Undo:** cheap: one list of steps.

## 7. Where do the search and filter buttons go?

**Decision:** on the title line, as two round icon buttons. "New recipe" becomes "New" and sits beside them (Roel, 2026-12-12, his own option next to the asked ones).

**Alternatives**
- **Title line, with "New" (chosen):** one line for the title, search, filters and New, so the list starts higher.
- Own row under the title, right-aligned (the recommended option).
- Title line with "New recipe" as a round + button on a phone.
- Title line that wraps on a narrow phone.

**Why:** the list starts higher. A screen reader still hears "New recipe". **Undo:** cheap: layout and one text.

**Replaces** [record 10 of Recipe import and units](20261208-import-and-units.md#10-where-does-import-go).

**Replaced by** [record 15](#15-what-does-new-show-on-a-phone) (2026-12-16): only its plus on a phone.

## 8. Does the type row also fill one line in the recipe editor?

**Decision:** yes, in both places: the filters panel and the recipe editor show as many types as fit on one line, then a "…" button (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Both places (chosen):** the same look everywhere.
- Filters panel only (the recommended option): the editor keeps three types and "…".

**Why:** one look in both places. **Undo:** cheap: add a setting to the type picker so the editor keeps three.

**Replaces** [record 5 of Recipes and the editor](20261207-recipes.md#5-how-are-recipe-types-shown-on-the-editor-page).

**Replaced by** [record 16](#16-how-many-lines-does-the-type-row-show) (2026-12-17): two lines.

## 9. What does a search show before the server answers?

**Decision:** the recipes of the list kept on the device whose name holds every search word, at once on each key; then the server's answer replaces them (Roel, 2026-12-13, from a line of the plan's Bugs and changes table; alternatives from Roel, 2026-12-18). Roel's reason (2026-12-14): "I want this local search in case the server doesn't reply at all, so when offline entirely."

**Alternatives**
- **The device first, then the server (chosen).**
- **Wait for the server:** the old way: one list and no changing cards, but "Searching…" each time and nothing offline.
- **Only the device:** at once, but no ingredient or author matches, because the device holds only names.

**Why:** the device holds the names already, so nothing shows "Searching…" for a round trip, and an offline member can still find a recipe. **Undo:** cheap: the client only.

## 10. Which filters apply to the device's matches?

**Decision:** online, the device shows its name matches only for a search text with no filter on; with a filter on, the page waits for the server. When the server fails or the device is offline, the matches are narrowed by the filters a summary can check (Type, Ready in, Mine). One cook, Must have, Leave out and Fits my food rules are off, and the status line says "Searching names only" (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Text only while online; the checkable filters when offline (chosen):** no card shows and then goes.
- Text only, with any filter on wait for the server (recommended).
- Also apply the checkable filters while online, and wait with the others.
- Ignore the filters, so the server's answer removes what a filter drops (Roel's first pick).

**Why:** the purpose is offline use; ignoring the filters while online makes cards show and then vanish. **Undo:** cheap: the client only.

## 11. What does a failed search show?

**Decision:** the device's name matches stay, with the line "Searching names only" ("Alleen op naam zoeken"), and "Some filters are off." when a filter that cannot be checked is on (Roel, 2026-12-14, from the autopilot question). With no match, or no list on the device, the line stays "Can't search right now. Try again in a moment."

**Alternatives**
- **Keep the device's name matches with a line that says they are names on this device (chosen, recommended).**
- Remove them and show only the failure line, as before.

**Why:** the purpose is offline use. **Undo:** cheap.

## 12. Where is the sort button while a search runs?

**Decision:** the status line ("Searching…", "1 recipe") and the sort button share one line. A long status wraps before it touches the button (Roel, 2026-12-14, from a line of the plan's Bugs and changes table).

**Alternatives**
- **One line (chosen):** the button never jumps down while the member types.
- Two lines (as built): the status above, the button under it.

**Why:** the button jumped down while typing. **Undo:** cheap: layout only.

**Replaced by** [record 19](#19-where-is-the-recipe-count-during-a-search) (2026-12-22), in part: the status beside the sort button.

## 13. How should a recipe list call that gets no answer end?

**Decision:** a recipe list call (a search, and the start screen's and the Find page's lists) that gets no answer within 10 seconds ends as a failure, and the usual failure shows: the device's matches and "Try again" (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **10 seconds on the recipe list call only (chosen):** the same limit as the health check. Other calls keep the browser's 100 seconds.
- 10 seconds, and fail at once when the health check marked the server unreachable.
- One limit of 15 to 20 seconds on every call: could cut off an AI import, not measured.
- Leave as is: with a filter on, no card shows for up to 100 seconds.

**Why:** the wait hid the device's matches. **Undo:** easy: one property, `RecipeApi.ListTimeout`.

**Replaced by** [record 10 of Offline use](20261221-offline-use.md#10-how-long-does-a-call-wait-for-an-answer) (2026-12-21), in part: the other calls.

## 14. How do the filters open?

**Decision:** in a popover over the list, like the sort menu: under the title line, the width of the column on a phone and 28 rem on a desktop, scrolling inside itself when it is tall, on the start screen and the Find page (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Popover like the sort menu (chosen):** the sort menu's look and code, no dimmed page and no focus trap.
- Modal sheet like the Share panel: dimmed page and a focus trap; the on-screen keyboard may cover the lower fields.
- Panel under the search row ([record 2](#2-where-do-the-filters-show-on-the-start-screen)): the first cards looked like part of the filters.

**Why:** cards right under the last filter line looked like part of the filters (Roel's row of the plan, 2026-12-14). **Undo:** cheap: client only.

**Replaces** [record 2](#2-where-do-the-filters-show-on-the-start-screen).

**Replaced by** [record 2 of Sheets](20261222-sheets.md#2-how-do-filters-sort-and-whos-eating-open-on-a-pc) (2026-12-22): they open in a sheet.

## 15. What does "New" show on a phone?

**Decision:** only its plus, below 416 px wide, so the title line holds search, Filters, Who's eating and New on one line (Roel, 2026-12-16, from the autopilot question).

**Alternatives**
- **Plus only on a phone (chosen, recommended):** one line, so the list starts higher. A screen reader still hears "New recipe".
- Keep the word "New": the four buttons move to a line under the title.

**Why:** the four buttons with the word do not fit next to the title at 360 px. **Undo:** cheap: styling only.

**Replaces** [record 7](#7-where-do-the-search-and-filter-buttons-go).

## 16. How many lines does the type row show?

**Decision:** two lines in both places, the filters panel and the recipe editor, with "…" at the end of line 2; with all nine on two lines there is no "…" (Roel, 2026-12-17, from the autopilot question).

**Alternatives**
- **Both places (chosen, recommended):** one look everywhere.
- Filters panel only: the editor keeps one line, and the picker gets a setting for the number of lines.

**Why:** on a phone one line holds two types, so "…" ended at about two thirds of the width. **Undo:** cheap: a setting on the picker.

**Replaces** [record 8](#8-does-the-type-row-also-fill-one-line-in-the-recipe-editor).

**Replaced by** [record 19 of Wide layout](20261218-wide-layout.md#19-what-changes-on-a-wide-screen) (2027-01-01), in part: a wide screen shows all types without "…".

## 17. Should the recipe list read each photo once?

**Decision:** yes, the dish photo and the box photo are joined once each, not read in six subqueries per recipe (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Read each photo once (chosen):** fewer reads for the same answer; the LINQ is a bit longer.
- Leave as is (recommended at the time): the change saves only about 1.8 ms of SQL, about 3% of the 67 ms whole list.

**Why:** fewer reads per recipe for the same answer. **Undo:** cheap: a code change only.

## 18. What should the list do about the translated-names query?

**Decision:** fix it in the same work: send its ids as one parameter, not one per recipe (Roel, 2026-12-18, from the autopilot question).

**Alternatives**
- **Take it into this work (chosen, recommended):** the query sent up to 2000 parameters and took 18 to 20 ms, more than the list query.
- A new row in the plan's Bugs and changes table: the fix waits for its own run.
- Leave it: the whole list's slowest call stays over the 100 ms budget.

**Why:** it was the bigger cost, and the whole list's slowest call was over the 100 ms budget. **Undo:** cheap: a code change only.

## 19. Where is the recipe count during a search?

**Decision:** always in the title, with "(…)" while searching; only "No recipes match" and the offline messages show as a line under the buttons (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Always in the title (chosen, recommended).**
- Keep the status line, on a line of its own: one more line during a search.

**Why:** the buttons don't move while the member types, which was the reason of [record 12](#12-where-is-the-sort-button-while-a-search-runs). **Undo:** easy.

**Replaces** [record 12](#12-where-is-the-sort-button-while-a-search-runs), in part: the status beside the sort button.

## 20. Where does the Draft filter go?

**Decision:** in the Filters panel, as a Draft / Published group, with a removable chip (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **A group in the Filters panel, next to cook time and types (chosen).**
- The other options: not recorded, to fill in with Roel.

**Why:** not recorded. **Undo:** easy.

## 21. When does the Status group show?

**Decision:** only when the member has a draft (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Only with a draft (chosen, recommended).**
- Always: the same panel for everyone, but Draft then finds nothing.

**Why:** without a draft it does nothing, as with the food rules switch. **Undo:** easy.

## 22. What do the two ingredient filters say in Dutch?

**Decision:** "Met" and "Zonder" (Roel, 2026-12-22, from a note line: the wording review's marks).

**Alternatives**
- **"Met" and "Zonder" (chosen, recommended):** short, and the chips under the search say "Met {0}" and "Zonder {0}".
- Keep "Moet bevatten" and "Laat weg": stricter and clearer the first time.

**Why:** the filter and its chips use the same words. **Undo:** easy, texts only.

## 23. Are recipes that are only on the device searched and filtered?

**Decision:** yes: the matches show above the results and count in the title (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Search and filter them too (chosen, recommended):** the Status group also shows when the only draft is unsent.
- Design it first: a tracker row, nothing changes now.
- Keep them hidden during a search or filter, and say so in the docs: no code, but the newest drafts go missing.

**Why:** with the Draft filter on, the newest drafts were gone and the count was too low. **Undo:** easy.

## 24. How many messages show when Mine, Others or Suggested hides every match?

**Decision:** one, about the choice, with "Clear search and filters" (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **One message (chosen, recommended):** also on the Find page for Suggested.
- Design it first: a tracker row, nothing changes now.
- Keep both: no change, but "No recipes match" is wrong there.

**Why:** recipes do match the search; the choice hides them. **Undo:** easy.

## 25. How should the filters sheet look with more filters?

**Decision:** option A: the common filters stay in view, and rating, last cooked, season, source and status sit under one folded "More filters" row (Roel, 2026-12-23, from the autopilot question; the options come from the design mockup).

**Alternatives**
- **A: common ones open (chosen, recommended):** type, time, diet, allergens, spice, easy or fancy and the ingredients in view, the rest under "More filters". Most picks stay one tap, but the sheet scrolls.
- B: everything folded: one short row per filter with its value behind it. Nearly all visible at once, but every pick takes one more tap, also type and time.

**Why:** most picks stay one tap. **Undo:** easy, the sheet's markup only.

## 26. When does the search forgive a typo?

**Decision:** only when a word finds nothing: a word of 4 letters or more that matches no known word is corrected to the nearest known words, one slip from 4 letters, two from 8 (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Only when nothing found (chosen, recommended):** "spagetti" shows the spaghetti recipes, with a line that says so. A word that finds something is never changed.
- Always, below the real matches: also finds more when a word already matches, but each search gets extra recipes the member did not ask for, such as "peer" also giving "peper".

**Why:** a search never gains recipes for a word that already matched. **Undo:** easy, one method and a response header.

**Replaces** [record 3](#3-how-is-the-typed-text-split-into-words), in part.
