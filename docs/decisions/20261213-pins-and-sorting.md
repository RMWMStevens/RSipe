# Pins, sorting and views

Source: the features "Home page sorting and pins", "Bug list 2026-12-13", "My recipes and Find recipes", "Home page: own and others' recipes, two type rows", "Bug list 2026-12-17 (c)" and "Recipe list header and Draft filter", 2026-12-13 to 2026-12-22. Only Roel's decisions are here.

## 1. Where do pinned recipes go?

**Decision:** at the top of the app's start screen: a pin button on the recipe page and a "Pinned" row above the list, per member (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Top of the app (chosen):** the pins are the member's own and are kept on the server.
- The phone's home screen: a web app can't do it per member, only fixed shortcuts that are the same for everyone.
- Both: the pinned row plus fixed shortcuts (New, Shopping list).

**Why:** only the in-app version can hold a member's own recipes. **Undo:** cheap: remove the button and the row; the pins table can stay unused.

## 2. Which ways can the list be sorted?

**Decision:** seven: Newest, Oldest, Popular, Quickest, Slowest, A to Z and Recent (Roel, 2026-12-13, from the autopilot question). [record 5](#5-what-changed-after-the-first-answers) changes this to eight options.

**Alternatives**
- **Seven (chosen):** A to Z and Recent cost little extra, and Recent uses the same view data as Popular.
- Six, without Recent.
- Only the five Roel named: Newest, Oldest, Popular, Quickest, Slowest.

**Why:** A to Z and Recent cost little, and Recent uses the same view data as Popular. **Undo:** cheap: an option list.

**Replaced by** [record 5](#5-what-changed-after-the-first-answers) (2026-12-13): eight sort options, with both directions.

## 3. What counts as one view?

**Decision:** once per member, recipe and day, also for a member's own recipes, and only opening the recipe page (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Once per member per recipe per day (chosen):** a recipe cooked every week rises, opening it five times in one evening counts once, and it gives "Recent".
- Once per member ever: most recipes soon tie in a small group.
- Every opening: simplest, but going back and forth inflates it, and there is no "Recent".

**Why:** it follows what people really use. **Undo:** medium: the stored rows can be counted another way later, but rows that were not stored can't come back.

## 4. How does a card look, and a draft?

**Decision:** a shorter draft line and a calmer card line: the ready-in time first, with a clock, then the types, then the author only for another member's recipe; a draft card shows only its "Draft" badge. A letter tile for a card without a photo is not made (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Shorter draft line and calmer card line (chosen):** no taller cards.
- A letter tile for cards without a photo.
- None of these.

**Why:** a calmer card without making every card taller. **Undo:** cheap: card markup and texts.

## 5. What changed after the first answers?

**Decision:** with nothing pinned, the whole Pinned block is hidden; every sort with a direction gets both directions, so the list has eight options: Recent, Newest (the default), Oldest, Popular, A to Z, Z to A, Time shortest first and Time longest first (instead of Quickest and Slowest); Recent is first in the sort menu; the pin button sits to the right of Print (Roel, 2026-12-13, his own wording).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** no empty heading, both directions where they make sense, the most used choice on top, the pin as the last button. **Undo:** cheap: the menu list and markup.

**Replaces** [record 2](#2-which-ways-can-the-list-be-sorted).

## 6. How does a pinned recipe show on its page?

**Decision:** the menu row says "Unpin" with a filled pin, and a small filled pin follows the recipe's name in the heading (Roel, 2026-12-14, from the autopilot question). The mark is not printed and has the accessible text "Pinned".

**Alternatives**
- **A mark by the name, as well as "Unpin" in the menu (chosen):** the state shows without opening the menu.
- Only in the menu, with "Unpin" and a filled pin, and nothing else on the page (recommended).

**Why:** once Pin is inside a closed menu, the button no longer shows the state. **Undo:** cheap: remove the mark.

## 7. How long are the recipe views kept?

**Decision:** designed first, not fixed in the maintenance pass: it is a row in the plan's Bugs and changes table, status Open (Roel, 2026-12-14, from the autopilot question).

**Alternatives**
- **Design it first (chosen):** pick the period, the cleanup job and how Popular counts, then build it.
- Fix it in the maintenance PR: delete views older than 12 months in the background runner, count Popular over those 12 months, with a test and a record.

**Why:** every opening of a recipe page is one `RecipeViews` row per member, recipe and day, and no row is ever deleted, while the privacy page says data has a set retention. The period and the Popular sort are product choices that need their own record. **Undo:** cheap: nothing is built yet.

**Replaced by** [record 9](#9-how-long-are-the-recipe-views-kept) (2026-12-15): the period, the job and Popular are decided.

## 8. Do pinned recipes of other members stay on the start screen's Pinned row?

**Decision:** yes: a recipe of another member that the member pinned stays on the start screen, in the Pinned row and in the list, with its author's name (Roel, 2026-12-14, from a question). Source: the feature "My recipes and Find recipes".

**Alternatives**
- **Pinned row on the start screen, also with the pins of other members (chosen):** the start screen holds the member's own recipes and every recipe they pinned.
- Only the member's own pins on the start screen: a pinned recipe of someone else is found through Find.
- No Pinned row on the start screen, and a Pinned row on the Find page instead.

**Why:** pinning keeps someone else's recipe at hand. **Undo:** easy: the start screen's query and the list copy on the device.

## 9. How long are the recipe views kept?

**Decision:** each member's day rows are kept 12 months, then a daily job adds them to a per-recipe total with no member and no day and deletes them; Popular counts the last 12 months (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **12 months, then a total (chosen):** the count stays for ever, with no personal data.
- Keep all rows while the account exists: fails the set-retention rule, and old rows serve no feature.
- Delete after 12 months and keep nothing: simplest, but the old count is lost.

**Why:** Roel asked whether keeping every row is allowed for privacy; the rule is a set retention for personal data. **Undo:** easy before rows are folded; a folded total can't be split again.

**Replaces** [record 7](#7-how-long-are-the-recipe-views-kept).

## 10. Which job folds the old recipe views?

**Decision:** an own daily service built like the photo sweep: first run 5 minutes after the start, then every day (Roel, 2026-12-15, from the autopilot question).

**Alternatives**
- **Own service (chosen):** one topic per file, and a failed run does not touch the photo sweep.
- Inside the photo sweep: one timer less, but photos and views share one failure.
- When a view is counted: no timer, but every view call does extra work.

**Why:** the job is only needed because rows are no longer kept for ever ([record 9](#9-how-long-are-the-recipe-views-kept)). **Undo:** easy.

## 11. How does adding someone's recipe to my own recipes work?

**Decision:** a new "Add to my recipes" row in the recipe page's new "+" menu, beside "Add to shopping list", not in the More menu (Roel, 2026-12-17, from the autopilot question). It builds on [record 11 of Recipes and the editor](20261207-recipes.md#11-what-does-the-start-screen-list-and-where-are-the-recipes-of-other-members).

**Alternatives**
- **New row in the "+" menu (chosen, Roel's own variant):** the recipe joins the start screen's list with its cook's name; one small new table.
- New row in the More menu beside Pin (the recommended option).
- Pin is the add: only a filter is added, and many pins make the Pinned row long.
- Pin also lists the recipe below: Pin then means two things.
- Replace Pin by Add: no Pinned row.

**Why:** Pin keeps a favourite in a short row; adding is a different wish. **Undo:** medium: the table can stay unused, the row and the list rule go.

## 12. Where does the All / Mine / Others filter go?

**Decision:** chips "All · Mine · Others" above the start screen's list, one tap, the pick kept on the device; Mine or Others hides the Pinned row (Roel, 2026-12-17, from the autopilot question).

**Alternatives**
- **Chips above the list (chosen, recommended):** the `.choice` look of the Find page's "Everyone / One cook".
- In the Filters popover: no extra line on the page, but two taps, and it lasts only for the session.

**Why:** one tap, and the pick stays. **Undo:** cheap: markup and one device setting.

**Replaces** [record 1 of Search and filters](20261208-search-and-filters.md#1-what-does-the-filter-do-about-my-groups), in part: "Mine".

**Replaced by** [record 17](#17-which-control-replaces-the-three-chips) (2026-12-22), in part: the chips.

## 13. Does the "Add to my recipes" row wait for the "+" menu?

**Decision:** no: the server side, the start list, the chips and the type rows are built first, and the row follows in its own small change once the "+" menu has merged (Roel, 2026-12-17, from the autopilot question).

**Alternatives**
- **Build now without the row (chosen, recommended):** the add table has no button until then, so the list rule is proven by API tests only.
- Wait for the "+" menu: one change in all, but nothing is built until that menu has a build place.
- Build the row in the More menu now: all in one change, but the "+" menu change then moves it.

**Why:** the "+" menu was only designed, with no branch. **Undo:** cheap.

## 14. When do the All, Mine and Others chips show?

**Decision:** only while the start list holds a recipe of someone else; without one the list is All (Roel, 2026-12-17, from a note line; alternatives from Roel, 2026-12-18).

**Alternatives**
- **Only with someone else's recipe (chosen):** the kept pick stays on the device and counts as All while the chips are gone, so it applies again when they come back.
- **Always shown:** the state before. The layout stays the same, but with only own recipes Mine and Others do nothing.

**Why:** with only own recipes the chips do nothing. **Undo:** easy: one rule in `RecipeOwnerFilter`.

## 15. Does "Mine" include a recipe added with "Add to my recipes"?

**Decision:** no: "Mine" means created by me, so an added recipe shows under "Others" (Roel, 2026-12-19, in his own words, to a maintenance finding: no contradiction with the row's name).

**Alternatives**
- **Mine = created by me (chosen):** the "Add to my recipes" row puts a recipe on the start list, the chips tell who made it.
- Added recipes count as Mine, or the row is renamed: not chosen.

**Why:** the chips are about the author. **Undo:** easy: one rule in `RecipeOwnerFilter`.

## 16. Where do the recipe count and the All / Mine / Others control go?

**Decision:** the count goes in the title, "Recipes (3)", instead of on the sort line, and the control goes on the sort line (Roel, 2026-12-19, from a note line).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** Roel's wish: the chips took too much space. **Undo:** easy: the client only.

## 17. Which control replaces the three chips?

**Decision:** one button, where each tap goes to the next of All, Mine and Others, with three dots (Roel, 2026-12-22, from the autopilot question; his own idea).

**Alternatives**
- **One button that steps through the values (chosen, recommended):** the fewest taps; Others is two taps away.
- A button that opens a small menu, like the sort button: all options show, but every change takes two taps.
- One joined pill with the three values: one tap each, but in Dutch it does not fit beside the sort button at 390 px or less.

**Why:** it takes the least space. **Undo:** easy: the client only.

**Replaces** [record 12](#12-where-does-the-all--mine--others-filter-go), in part: the chips.

**Replaced by** [record 20 of Wide layout](20261218-wide-layout.md#20-what-goes-in-homes-sidebar) (2027-01-02), in part: Home's wide sidebar has three direct picks; the phone keeps this button.

## 18. Is the line with the two buttons above or below the Pinned row?

**Decision:** above the Pinned row (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Above (chosen, recommended):** the line never moves.
- Below: the sort button stays right above the cards it sorts, but the line jumps up from All to Mine.

**Why:** Mine and Others hide the Pinned row, so a button under it would move away under the finger. **Undo:** easy.

## 19. Does the count in the title include the pinned recipes?

**Decision:** yes: it counts every recipe shown (Roel, 2026-12-22, from the autopilot question).

**Alternatives**
- **Every recipe shown (chosen, recommended).**
- Only the cards below the Pinned row.

**Why:** the title is above the whole page. **Undo:** easy.
