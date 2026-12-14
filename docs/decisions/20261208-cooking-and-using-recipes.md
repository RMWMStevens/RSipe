# Cooking and using recipes

Source: the features "Step timers", "Cooking mode", "Search box and basic filters", "Shopping list summed across recipes", "Food rules per user", "Recipe page: Start button and batches", "Home page filters", "Small whole-app fixes", "Cooking mode: full screen and swipe anywhere", "Bug list 2026-12-13" and "My recipes and Find recipes", 2026-12-08 to 2026-12-14. Only Roel's decisions are here.

## 1. What does a step timer do on a locked phone?

**Decision:** the screen stays on while a timer that ends within the hour runs and the app is open. If the phone locks or the app is hidden, the timer keeps its end time and rings at once when the app is back, with "Done, 3 min ago". No server, no permission prompt (Roel, 2026-12-08).

**Alternatives**
- **Screen on, ring on return (chosen):** works with no server and no prompt. It does not ring on a locked phone.
- Same, plus a notification try: the app asks for notification permission at the first timer. Works only in the 1 to 5 minutes before Chrome freezes the app, and on Android 8 and newer a web notification can't vibrate by itself. One more prompt for a small gain.
- Server push now: the server sends a push at the end time, so it rings on a locked phone (Android; iPhone only from the installed app). Needs push keys, a subscription per device, a scheduler on the server and a login: effort M instead of S, usable only once login is on. Join requests and freezer reminders need this push work anyway.

**Why:** a web app can't sound an alarm on a locked phone by itself. Chrome freezes a background app after 1 to 5 minutes, an iPhone within seconds, and Chrome dropped its way to schedule a local notification. **Undo:** push can be added later.

## 2. How long does a finished timer sound?

**Decision:** a short chime every few seconds until Stop is tapped, but quiet after 1 minute. It then stays shown as Done (Roel, 2026-12-08).

**Alternatives**
- **Until Stop, max 1 minute (chosen):** like a kitchen timer, without ringing on in an empty kitchen. It vibrates with each chime on Android while the app is open; an iPhone can't vibrate from a web app.
- Once: one chime of about 2 seconds, then Done. Quiet, but easy to miss across the kitchen.
- Until Stop, no limit: like an alarm clock. Keeps ringing when the cook left the room.

**Why:** kitchen-timer behaviour without the empty-kitchen problem. **Undo:** not recorded.

## 3. What does cooking mode do about allergy warnings?

**Decision:** leave it to the two features that make warnings. Cooking mode shows none itself. The plan rows "Food rules per user and group" and "Allergen and diet icons" now say their warnings or icons also show in cooking mode (Roel, 2026-12-08).

**Alternatives**
- **Leave to those features (chosen):** no warnings here, no API change. Cooking mode shows no warning until one of those features is built.
- Show allergens now: send each ingredient's allergen flags with the recipe and show "Contains: milk, peanuts" on the recipe page and every cooking-mode screen. Pulls part of "Allergen and diet icons" into this feature; the seed list's allergen labels were not checked yet.
- Wait for warnings: hold cooking mode until one of those features has built warnings. Delays cooking mode.

**Why:** at that time the app showed no allergy warning anywhere, and the recipe API sent no allergens. The food rules feature later built warnings (records 16 to 19). **Undo:** the other features add the warnings.

## 4. Can a cook tick off a step in cooking mode?

**Decision:** no step ticks for now. Only the place is kept (you are on step 5); ingredients still get ticks. Kept as a later improvement, with room left for it in the design (Roel, 2026-12-08): "Don't go with ticks for now, but keep it open as a future improvement".

**Alternatives**
- **No step ticks (chosen):** simplest, but the plan asked for steps to tick off.
- Own checkbox: a big "Step done" checkbox on each step screen, apart from Next. Moving on doesn't tick, so a step that still runs (rice on its timer) stays open. Two taps to tick and move on.
- Done ticks and moves on: one big "Done, next" button ticks the step and opens the next. One tap per step, but easy to tick a step that still runs.

**Why:** Roel's call. **Undo:** cheap; kept open as a future improvement.

## 5. Does cooking mode keep the screen on, and for how long?

**Decision:** the screen is held on while cooking mode is open. It is let go after 30 minutes without a touch, unless a running timer that ends within the hour needs it. The next touch takes it again (Roel, 2026-12-08).

**Alternatives**
- **Off after 30 min idle (chosen):** a cook who walks away does not drain the battery all day.
- Always while open: simplest. A phone left on the counter stays lit until cooking mode is closed or the battery runs out.
- Only with a timer: the screen stays on only while a timer runs. Does not meet the plan's "screen kept on".

**Why:** the recommended option, chosen by Roel. **Undo:** not recorded. Caveat: not proven on an iPhone (check 6 in the Apple device checks).

## 6. Is the cooking mode mockup the design to build?

**Decision:** yes, as drawn, but with the step tick removed from the step screens and the tick icons in the steps overview changed to step numbers (Roel, 2026-12-08).

**Alternatives**
- **Approved as drawn (chosen):** build it this way. Small layout calls are made in the build and logged in the note. The drawn step tick had to go, to match record 4.
- Comments on the mockup: Roel comments first, the design waits and the mockup changes. Slower.
- Build, steer on the PR: build now; Roel looks at the PR's screenshots and steers there. Changes come after the build.

**Why:** the mockup shows five screens ("Start cooking" button, ingredients with checkboxes, a step in large text with its timer, a ticked step, the steps overview with "Finish cooking"). **Undo:** not recorded.

## 7. How does a cook move between steps by touch?

**Decision:** swipe left for Next, swipe right for Back, anywhere on the cooking screen. The steps overview ignores swipes. While the page is zoomed in by pinching, a sideways drag is not a swipe, so the cook can still pan along the text (Roel, 2026-12-08).

**Alternatives:** not recorded, to fill in with Roel.
- Dropped: a style rule that blocks panning, because it blocked panning along zoomed text.

**Why:** not recorded. **Undo:** not recorded.

## 8. How does a first-time cook learn about the swipe?

**Decision:** small arrows that pulse, not a text popup. They show each time cooking mode opens (3 pulses in the first 3 seconds, within the 5 seconds of WCAG 2.2.2). A screen reader gets the same sentence as hidden text. No arrows on a device with a mouse, because a mouse cannot swipe (Roel, 2026-12-08).

**Alternatives**
- **Pulsing arrows (chosen):** one glance, no reading with messy hands, no tap, no space. A first-time cook may not read a pulsing arrow as "swipe".
- Text popup: a sentence that says swipe. Better for a first-time cook, but it would cover the step or need a dismiss.

**Why:** the arrows cost nothing, and a cook who forgot the swipe sees them again (R15). **Undo:** not recorded.

## 37. Where does a swipe turn the page in cooking mode?

**Decision:** anywhere on the page, edge to edge: every spot between the app's top bar and the timers bar, below, beside and on the buttons, and the side strips on a phone held sideways (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **The page, edge to edge (chosen):** a change of the layout only. The top bar and the timers bar keep their own taps and scrolling.
- The whole screen, with the top bar and the timers bar too: needs a listener on the whole page in the app's script, and a sideways drag over a timer row would turn the page.

**Why:** the recommended option; it fixes the dead area below the buttons without new script. **Undo:** cheap: a style change.

## 38. Does cooking mode keep the app's top bar?

**Decision:** yes, the top bar with the theme, RSipe, the shopping list and the account stays (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Keep it (chosen):** theme and shopping list stay one tap away.
- Hide it in cooking mode: about 53 px more room for the step text, but the theme and the shopping list are out of reach until cooking mode closes.

**Why:** the recommended option; the wish was only about the gap at the bottom of the screen. **Undo:** cheap: a style change.

## 9. What does the filter do about "My groups"?

**Decision:** leave it out now. The filter has Everyone, Mine and One cook. The Groups feature adds "My groups" once groups exist (Roel, 2026-12-08).

**Alternatives**
- **Leave it out now (chosen):** keeps the work at size S. The filter is not complete until Groups is built.
- Wait for Groups: hold the whole feature until the Groups row is designed and built. The filter ships complete, but later.
- Build groups here: add a minimal group table (name and members, no food rules) and "My groups". Grows the work from S to about M and overlaps the Groups row.

**Why:** at that time groups did not exist: the plan row "Groups" was Not started and the database had no group table. **Undo:** Groups adds the option later.

## 10. Where do the filters show on the start screen?

**Decision:** a panel that opens under the search row, as drawn in the mockup (4 phone screens: search with results, panel open, chips for active filters, "No recipes match"). Not a separate page and not a pop-up window. Roel approved the mockup, 2026-12-08.

**Alternatives**
- **Panel under the search row (chosen):** the panel pushes the list down and the results show right below it. No pop-up and no focus trap (keyboard users stuck inside it).
- Filters on their own page: the Filters button opens a page with the same controls and a "Show n recipes" button back to the list.
- Pop-up window: rejected, as it needs a focus trap.

**Why:** the results show right under the filters. **Undo:** not recorded.

## 11. How is the typed text split into words?

**Decision:** the text is split into words of letters and digits, and every other character ends a word. So "kip, curry" and "kip,curry" both find kip and curry. A text with no words (for example "%%") is no search and lists everything. Case, accents, extra spaces, tabs and non-breaking spaces are ignored. Roel, 2026-12-09: trim punctuation, assume users slip, handle the cheap slips.

**Alternatives**
- **Split at every non-letter (chosen):** covers a slip with a space and a slip without one.
- Trim only the ends of each space-separated word: "kip," becomes "kip", but "kip,curry" (no space) stays one word, and that slip is common.
- Fuzzy matching, spelling correction, stemming: not added. Roel asked to be told before any such thing is built; they are listed for him in the note.

**Why:** each word is part of the typed text, so whatever the old search found, the new one still finds. **Undo:** not recorded.

## 12. How does the ingredient filter work?

**Decision:** the picker offers catalogue ingredients only. "Must have" means all the picked ingredients, and "leave out" means none of the picked ones. Words typed in the search box cover word matches. From Roel's plan text ("required or excluded with a picker").

**Alternatives:** not recorded, to fill in with Roel.

**Why:** not recorded. **Undo:** not recorded.

## 13. Does the shopping list sort by supermarket section?

**Decision:** yes, in this feature, in the built-in section order. The plan's separate row for sorting is taken into this feature. Staples (salt, oils, spices) show below the list as "You'll also need: ... Check you have them", are not exported, and a tap moves one onto the list. Each member's own section order stays for later (Roel, 2026-12-10).

**Alternatives**
- **Include, default order (chosen):** only screen work: the catalogue already holds sections (13 in use) and staples (31) for all 206 seed ingredients, so there is no database change.
- Include, with own order: same, plus a section order per member (a new column and a screen to reorder). Makes the feature about twice as big.
- Sum only: lines in alphabetical order, staples on the list like any other ingredient. The sorting row stays Not started for a later feature.

**Why:** the catalogue already has the data. **Undo:** the member's own order can be added later.

## 14. Where is the list of picked recipes kept?

**Decision:** on the device, in the browser's storage, like the place in cooking mode. It survives a reload and a restart, and is forgotten at sign-out. Each device has its own list, and a partner's list is separate (Roel, 2026-12-10).

**Alternatives**
- **On the device (chosen):** no database change and no API. A phone and a PC do not share a list.
- On the server, per member: a new table and API. The same list on phone and PC, but more code and a database change. The week plan may later want its own server-side store anyway.

**Why:** it needs no migration and no API. **Undo:** possible with more work: a server store needs a new table and API.

## 15. How do recipes get onto the shopping list?

**Decision:** with an "Add to shopping list" button on the recipe page, next to Print and Share, at the servings shown. The list page sits behind a cart button in the header with a count. There the servings change or a recipe is removed (Roel, 2026-12-10).

**Alternatives**
- **Button on the recipe page (chosen):** one recipe at a time.
- Also tick on the recipe list: the button, plus a select mode on the recipe list to add several recipes at their own yield in one go. More screen work on the busiest screen.

**Why:** not recorded. **Undo:** the select mode can be added later.

## 27. Which icon does the shopping list button show?

**Decision:** a list icon, in every place the app drew the cart: the header button and the "Add to shopping list" button (Roel, 2026-12-11, from his bug row; the options are complete). It replaces the cart of record 15. Source: the feature "Small whole-app fixes".

**Alternatives**
- **A list icon (chosen):** matches the page, which is a list.
- A cart: as built on 2026-12-10. Reads as shopping, but the page is a list, not a shop.

**Why:** Roel's pick. **Undo:** easy.

## 16. What does a diet setting do in food rules?

**Decision:** a diet setting (none, vegetarian or vegan) on the food rules page, and a fitting variation is picked automatically. Vegetarian warns about meat and fish, vegan also about the rest. When the original recipe breaks the diet or an allergen rule and the recipe has a variation with the matching code (Vegan, Vegetarian, Gluten free, Dairy free), the page opens in that variation with a line "Shown as {name} for your food rules". The picker switches back, and a link that names a variation still wins (Roel, 2026-12-10, answer "Diet").

**Alternatives**
- **Diet + pick a fitting variation (chosen):** the page may open in a variation the cook did not pick; the line says so.
- Diet setting, warnings only: warns and filters like an avoid rule, but the page always opens at Original. Auto-apply waits for the Swaps row.
- No diet setting now: only rules on an ingredient or an allergen. A vegetarian adds rules by hand; the diet setting comes later with swaps.

**Why:** recipes already know their diet from the catalogue, and the author's variations carry a code. The contributed variations design proposed moving "auto-apply a fitting variation" into this feature. **Undo:** not recorded.

## 17. What does a "dislike" rule do?

**Decision:** a quiet note. Both kinds of rule are stored. A disliked ingredient gets a quiet mark on the recipe page and in cooking mode ("You don't like mushrooms"), with no strike-through, and the filter ignores it. Ranking by dislikes comes with "Who's eating" (Roel, 2026-12-10, answer "Dislike").

**Alternatives**
- **A quiet note (chosen):** a dislike does not change the recipe list yet.
- Avoid only for now: only avoid rules; dislike is added when "Who's eating" can rank by it. No dislike rule until then.
- Same as avoid: one kind of rule; every rule warns, strikes through and counts for the filter. A dislike would look as strong as an allergy.

**Why:** ranking exists only once "Who's eating" suggestions are built (Could, Not started). **Undo:** ranking by dislikes comes with "Who's eating".

## 18. What happens with an ingredient that has no allergen or diet labels?

**Decision:** warn with "check", and keep the recipe in the filter. The recipe page and cooking mode show "Check {name}: no allergen labels yet". The "Fits my food rules" filter hides only known conflicts, and its help text says unlabelled ingredients are not checked (Roel, 2026-12-10, answer "No labels").

**Alternatives**
- **Warn "check", filter keeps it (chosen):** an unlabelled ingredient can stay in a filtered list.
- Warn "check", filter hides it: safer for allergies, but new recipes with a new ingredient drop out of the filtered list until someone labels it.
- Ignore unlabelled: only known labels count, no extra warning. Warnings are only as good as the labels.

**Why:** a new ingredient typed in by a member has no labels until someone sets them. All 206 seed ingredients are labelled (81 with an allergen, 125 with none, none unknown, measured on a migrated database), so a "check" comes from an ingredient a member added. Roel still checks the seed's allergen labels after the merge, at his wish. **Undo:** not recorded.

## 19. How do food rules show on the recipe list?

**Decision:** a recipe that breaks an avoid rule or the diet gets a small warning icon with text on its list card. A "Fits my food rules" switch in Filters hides those recipes. It is off at each start, like the other filters, and shows only when the member has an avoid rule (Roel, 2026-12-10, answer "List").

**Alternatives**
- **Mark + optional filter (chosen):** conflicting recipes stay visible unless the member turns the switch on.
- Filter only: no mark on the cards; the switch in Filters, off at each start. No warning on the cards.
- Filter on by default: for a member with rules, the list starts with the filter on, shown as a chip that can be removed. Conflicting recipes are out of sight until it is turned off.

**Why:** filters on the recipe list last for the app session only. **Undo:** not recorded.

## 20. Are food rules per member or per group?

**Decision:** per member only. Group rules come with the Groups row (Roel, through the autopilot notes, 2026-12-10).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** no group exists in the code yet. **Undo:** group rules are planned with the Groups row.

## 21. What does the button that opens cooking mode say?

**Decision:** "Start" (Dutch "Start") for every recipe, in place of "Start cooking" (Roel, 2026-12-11, from his bug row).

**Alternatives**
- **"Start" for every recipe (chosen):** one short word that fits a cake as well as a stew.
- A text per recipe type, such as "Start baking" for a baking recipe: fits better, but needs a text for each type and a rule for recipes with several types.

**Why:** "Start cooking" makes no sense for a baking recipe. **Undo:** a text change.

## 22. Which recipes scale in batches?

**Decision:** every recipe whose yield is in pieces. The yield the author wrote is one batch. No editor, database or API change (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Every recipe in pieces (chosen):** a pieces recipe is already written as a batch ("25 cookies"), so nothing new is stored.
- A switch "Scale in whole batches" on page 1 of the editor, for any yield unit: the author decides, but it needs a migration and an editor field.
- Only recipes of the type Baking: a meatball recipe in pieces would keep stepping by 1.

**Why:** the first option needs no new data. **Undo:** a code change only.

## 23. What does the stepper on a batch recipe count?

**Decision:** batches: "Makes − 2 + batches · 50 pieces", on the recipe page and the shopping list. The amounts behind it are still counted in pieces (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Count batches (chosen):** the + adds a batch, as Roel's bug row asks.
- Count pieces and step a whole batch: "− 50 + pieces · 2 batches". The field stays in pieces, but the + jumps by 25 and reads oddly next to the field.

**Why:** a cook thinks in batches for cookies. **Undo:** a code change only.

## 24. May a batch recipe go below one batch?

**Decision:** yes: ½, 1, 2, 3 … batches (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **½, 1, 2, 3 batches (chosen):** some bakers halve a recipe.
- Whole batches only: every amount is an exact multiple, which is simpler.

**Why:** Roel's pick. **Undo:** a code change only.

## 25. How does half a batch work for an odd yield?

**Decision:** ½ batch is always there. For 25 pieces it shows "½ batch · about 12 pieces" (rounded down), and servings can hold a half (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **½ always (chosen):** every batch recipe gets the same choices. Servings are numbers with a decimal part, and a kept half ("12.5") is skipped by a release that has no batches.
- ½ only when the pieces split evenly, servings stay whole numbers: simpler data, but a recipe of 25 pieces gets no ½.
- No ½ after all.

**Why:** Roel's pick. **Undo:** cheap in code. A half kept on a phone is skipped by an older release, and the other kept places and list entries stay.

## 26. Should RSipe know pack sizes?

**Decision:** later, as an idea in the plan's Ideas inbox. Not in this feature (Roel, 2026-12-11, from the autopilot question).

**Alternatives**
- **Later, as an idea (chosen):** whole batches already give whole sachets (8 g vanilla sugar × 2 = 16 g).
- In this feature, with a pack-size column in the ingredient catalogue and a shopping list that rounds up to packs: bigger, and needs pack sizes for the seed ingredients.
- Not needed.

**Why:** the first option keeps this feature small. **Undo:** nothing is built.

## 28. Does the ready-in filter have one handle or two?

**Decision:** two handles, a shortest and a longest time (Roel, 2026-12-12, from the autopilot question of the feature "Home page filters").

**Alternatives**
- **Two handles (chosen):** "15 min to 45 min". It matches the "min-max range" in his bug row. It needs one new optional value in the API, and older apps keep working.
- One handle: "at most 45 min", the label as before. No API change.

**Why:** it matches the "min-max range" in his bug row. **Undo:** cheap: drop the second handle. The API value can stay unused.

## 29. How does the ready-in slider step?

**Decision:** growing steps: 5 minutes up to 1 hour, 15 minutes up to 2 hours, 30 minutes up to 4 hours, then hours, then days (Roel, 2026-12-12, from the autopilot question).

**Alternatives**
- **Growing steps (chosen):** short times stay easy to set. Stops can be odd numbers like 35 or 70 minutes.
- Only the times the recipes have: every move changes the result, but the stops are uneven.
- Even 5-minute steps: simple, but a 2-day recipe squeezes the first hour into a few pixels.

**Why:** short times stay easy to set when one long recipe is in the list. **Undo:** cheap: one list of steps.

## 30. Where do the search and filter buttons go?

**Decision:** on the title line, as two round icon buttons. "New recipe" becomes "New" and sits beside them (Roel, 2026-12-12, his own option next to the asked ones).

**Alternatives**
- **Title line, with "New" (chosen):** one line for the title, search, filters and New, so the list starts higher.
- Own row under the title, right-aligned (the recommended option).
- Title line with "New recipe" as a round + button on a phone.
- Title line that wraps on a narrow phone.

**Why:** the list starts higher. A screen reader still hears "New recipe". **Undo:** cheap: layout and one text.

## 31. Does the type row also fill one line in the recipe editor?

**Decision:** yes, in both places: the filters panel and the recipe editor show as many types as fit on one line, then a "…" button (Roel, 2026-12-12, from the autopilot question). This replaces the fixed three types of [record 5 in recipe data](20261207-recipe-data.md#5-how-are-recipe-types-shown-on-the-editor-page).

**Alternatives**
- **Both places (chosen):** the same look everywhere.
- Filters panel only (the recommended option): the editor keeps three types and "…".

**Why:** one look in both places. **Undo:** cheap: add a setting to the type picker so the editor keeps three.

## 32. Where do pinned recipes go?

**Decision:** at the top of the app's start screen: a pin button on the recipe page and a "Pinned" row above the list, per member (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Top of the app (chosen):** the pins are the member's own and are kept on the server.
- The phone's home screen: a web app can't do it per member, only fixed shortcuts that are the same for everyone.
- Both: the pinned row plus fixed shortcuts (New, Shopping list).

**Why:** only the in-app version can hold a member's own recipes. **Undo:** cheap: remove the button and the row; the pins table can stay unused.

## 33. Which ways can the list be sorted?

**Decision:** seven: Newest, Oldest, Popular, Quickest, Slowest, A to Z and Recent (Roel, 2026-12-13, from the autopilot question). Record 36 changes this to eight options.

**Alternatives**
- **Seven (chosen, then changed by record 36):** A to Z and Recent cost little extra, and Recent uses the same view data as Popular.
- Six, without Recent.
- Only the five Roel named: Newest, Oldest, Popular, Quickest, Slowest.

**Why:** A to Z and Recent cost little, and Recent uses the same view data as Popular. **Undo:** cheap: an option list.

## 34. What counts as one view?

**Decision:** once per member, recipe and day, also for a member's own recipes, and only opening the recipe page (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Once per member per recipe per day (chosen):** a recipe cooked every week rises, opening it five times in one evening counts once, and it gives "Recent".
- Once per member ever: most recipes soon tie in a small group.
- Every opening: simplest, but going back and forth inflates it, and there is no "Recent".

**Why:** it follows what people really use. **Undo:** medium: the stored rows can be counted another way later, but rows that were not stored can't come back.

## 35. How does a card look, and a draft?

**Decision:** a shorter draft line and a calmer card line: the ready-in time first, with a clock, then the types, then the author only for another member's recipe; a draft card shows only its "Draft" badge. A letter tile for a card without a photo is not made (Roel, 2026-12-13, from the autopilot question).

**Alternatives**
- **Shorter draft line and calmer card line (chosen):** no taller cards.
- A letter tile for cards without a photo.
- None of these.

**Why:** a calmer card without making every card taller. **Undo:** cheap: card markup and texts.

## 36. What changed after the first answers?

**Decision:** with nothing pinned, the whole Pinned block is hidden; every sort with a direction gets both directions, so the list has eight options: Recent, Newest (the default), Oldest, Popular, A to Z, Z to A, Time shortest first and Time longest first (instead of Quickest and Slowest); Recent is first in the sort menu; the pin button sits to the right of Print (Roel, 2026-12-13, his own wording).

**Alternatives:** not offered: these are Roel's own wishes.

**Why:** no empty heading, both directions where they make sense, the most used choice on top, the pin as the last button. **Undo:** cheap: the menu list and markup.

## 71. Do pinned recipes of other members stay on the start screen's Pinned row? (a later decision on 32)

**Decision:** yes: a recipe of another member that the member pinned stays on the start screen, in the Pinned row and in the list, with its author's name (Roel, 2026-12-14, from a question). Source: the feature "My recipes and Find recipes".

**Alternatives**
- **Pinned row on the start screen, also with the pins of other members (chosen):** the start screen holds the member's own recipes and every recipe they pinned.
- Only the member's own pins on the start screen: a pinned recipe of someone else is found through Find.
- No Pinned row on the start screen, and a Pinned row on the Find page instead.

**Why:** pinning keeps someone else's recipe at hand. **Undo:** easy: the start screen's query and the list copy on the device.

## 39. How does the recipe page's top row fit the Pin button?

**Decision:** Edit becomes a round pencil button with no text, like Share, Print and Pin, in the order Back, Edit, Share, Print, Pin (Roel, 2026-12-13, from the autopilot question). Its name is "Edit", in Dutch "Bewerken": that replaces [record 43](20261207-look-language-and-install.md#43-which-words-go-on-the-back-buttons-a-later-decision-on-37)'s "Wijzig" for this button only, because the pencil has no visible text to keep short; the other Edit buttons (variations) still say "Wijzig".

**Alternatives**
- **Icon-only Edit (chosen):** all five items fit on one line at 360 and 390 px in English and Dutch; at 320 px Pin wraps to a second line (Edge, Release publish, 2026-12-13).
- A shorter back button, for example "Back" instead of "Recipes": saves width, but says less about where it goes.
- Leave it: Edit goes to a second line at 360 px in both languages and at 390 px in Dutch (Edge, Release publish, commit `3501058`).

**Why:** everything fits on one line, with the same round shape for every action. **Undo:** cheap: the markup of the row and one text string.

Later: Share, Print and Pin moved into a More menu, so the row is Back, Edit and More ([record 65](20261207-look-language-and-install.md#65-how-does-the-recipe-pages-top-row-fit-share-print-and-pin-a-later-decision-on-11-and-39)).

## 61. How long are the recipe views kept?

**Decision:** designed first, not fixed in the maintenance pass: it is a row in the plan's Bugs and changes table, status Open (Roel, 2026-12-14, from the autopilot question). Source: the maintenance pass of 2026-12-14.

**Alternatives**
- **Design it first (chosen):** pick the period, the cleanup job and how Popular counts, then build it.
- Fix it in the maintenance PR: delete views older than 12 months in the background runner, count Popular over those 12 months, with a test and a record.

**Why:** every opening of a recipe page is one `RecipeViews` row per member, recipe and day, and no row is ever deleted, while the privacy page says data has a set retention. The period and the Popular sort are product choices that need their own record. **Undo:** cheap: nothing is built yet.

## 62. What shows when the food rules fail to load?

**Decision:** designed first, not fixed in the maintenance pass: it is a row in the plan's Bugs and changes table, status Open (Roel, 2026-12-14, from the autopilot question). Source: the maintenance pass of 2026-12-14.

**Alternatives**
- **Design it first (chosen):** decide where the notice with Try again shows (recipe page, cooking mode, shopping list), its text in both languages and its look.
- Fix it in the maintenance PR: a load-failed state in the store and one warning line with Try again on the recipe page and the cooking page, with the look left to Claude.

**Why:** when `GET /api/v1/me/food-rules` fails, every page acts as if the member has no rules, so a member who avoids milk sees butter with no warning. The fix adds a notice to several pages, so its look is a design question. **Undo:** cheap: nothing is built yet.

## 67. What does a search show before the server answers?

**Decision:** the recipes of the list kept on the device whose name holds every search word, at once on each key; then the server's answer replaces them (Roel, 2026-12-13, from a line of the plan's Bugs and changes table). Source: the feature "Bug list 2026-12-13". Roel's reason (2026-12-14): "I want this local search in case the server doesn't reply at all, so when offline entirely."

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the device holds the names already, so nothing shows "Searching…" for a round trip, and an offline member can still find a recipe. **Undo:** cheap: the client only.

## 68. Which filters apply to the device's matches?

**Decision:** online, the device shows its name matches only for a search text with no filter on; with a filter on, the page waits for the server. When the server fails or the device is offline, the device's matches are narrowed by the filters a summary can check (Type, Ready in, Mine); One cook, Must have, Leave out and Fits my food rules are off, and the status line says "Searching names only" (Roel, 2026-12-14, from the autopilot question, with the correction he invited). Source: the feature "Bug list 2026-12-13".

**Alternatives**
- **Text only while online; the checkable filters when offline (chosen):** no card shows and then goes, and an offline member still gets Type, Ready in and Mine.
- Text only, with any filter on wait for the server (recommended).
- Also apply the checkable filters while online, and wait with the others.
- Ignore the filters, so the server's answer removes what a filter drops (Roel's first pick: "I think then 3 makes the most sense but you may correct me here").

**Why:** the purpose is offline use; ignoring the filters while online makes cards show and then vanish. **Undo:** cheap: the client only.

## 69. What does a failed search show?

**Decision:** the device's name matches stay, with the line "Searching names only" ("Alleen op naam zoeken"), and "Some filters are off." when a filter that cannot be checked is on (Roel, 2026-12-14, from the autopilot question). Source: the feature "Bug list 2026-12-13". With no match, or no list on the device, the line stays "Can't search right now. Try again in a moment."

**Alternatives**
- **Keep the device's name matches with a line that says they are names on this device (chosen, recommended).**
- Remove them and show only the failure line, as before.

**Why:** the purpose is offline use. **Undo:** cheap.
