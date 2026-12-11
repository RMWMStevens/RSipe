# Cooking and using recipes

Source: the features "Step timers", "Cooking mode", "Search box and basic filters", "Shopping list summed across recipes" and "Food rules per user", 2026-12-08 to 2026-12-10. Records 1 to 4 are step timers, 5 to 13 cooking mode, 14 to 25 search and filters, 26 to 34 the shopping list, 35 to 45 food rules. Records 1, 2, 5, 6, 7, 8, 14, 15, 26, 27, 28, 35, 36, 37 and 38 are from the autopilot question (options complete). All other records are from a note line (alternatives missing, to fill in with Roel).

## 1. What does a step timer do on a locked phone?

From the autopilot question (step timers).

**Decision:** the screen stays on while a timer that ends within the hour runs and the app is open. If the phone locks or the app is hidden, the timer keeps its end time and rings at once when the app is back, with "Done, 3 min ago". No server, no permission prompt. Roel, 2026-12-08 12:08.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Screen on, ring on return (chosen)** | As in the decision. | Works with no server and no prompt. It does not ring on a locked phone. |
| Same, plus a notification try | As the first option, and the app asks for notification permission at the first timer, to show a notification at the end while it is hidden. | Works only in the 1 to 5 minutes before Chrome freezes the app. On Android 8 and newer a web notification can't vibrate by itself. One more prompt for a small gain. |
| Server push now | The server sends a push at the end time, so it rings on a locked phone (Android; iPhone only from the installed app). | Needs push keys, a subscription per device, a scheduler on the server and a login. Effort M instead of S, and usable only once login is on. Join requests and freezer reminders need this push work anyway. |

**Why:** a web app can't sound an alarm on a locked phone by itself. Chrome freezes a background app after 1 to 5 minutes, an iPhone within seconds, and Chrome dropped its API for a scheduled local notification. Push costs more and needs the login. Source: the step timers note, Decisions and the question's research.

**Reversible?** Yes: push can be added later (the question says other features need it anyway).

**Review:** open.

## 2. How long does a finished timer sound?

From the autopilot question (step timers).

**Decision:** a short chime every few seconds until Stop is tapped, but quiet after 1 minute. It then stays shown as Done. Roel, 2026-12-08 12:08.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Until Stop, max 1 minute (chosen)** | As in the decision. It vibrates with each chime on Android while the app is open; an iPhone can't vibrate from a web app. | Like a kitchen timer, without ringing on in an empty kitchen. |
| Once | One chime of about 2 seconds, then Done. | Quiet, but easy to miss across the kitchen. |
| Until Stop, no limit | Like an alarm clock: goes on until Stop is tapped. | Keeps ringing when the cook left the room. |

**Why:** it is the kitchen-timer behaviour without the empty-kitchen problem. Source: the step timers note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 3. Where do timers live, and is there a server part?

From a note line (step timers). Who: not recorded; the note is dated 2026-12-08.

**Decision:** timers work in the app only, with no server part. They run across the whole app (a bar shows them on every page), not per page.

**Alternatives:** not recorded, to fill in with Roel. The note says only what was not taken: a timer per page, and a server part (push belongs to join requests and freezer reminders).

**Why:** the plan's "tap-to-start timer" needs no server. Roel's brief asks for several timers at once, and a cook may run two recipes. Source: the step timers note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 4. What if the app is open in two windows, each with timers?

From a note line (step timers).

**Decision:** not handled. Each window writes its own whole list of timers, so they can overwrite each other. It is written down in the feature's docs. Claude, 2026-12-08 ("may be undone").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Leave it (chosen)** | Document the limit. | Two windows can overwrite each other's timers. |
| Sync the windows | Windows listen to each other's changes. | Also needs rules for two windows ringing at once. The cost is more than the case is worth for a family app. |

**Why:** a family app rarely has two windows running timers. Source: the step timers note, change round after the first review, finding 10.

**Reversible?** Yes, the note says the choice may be undone.

**Review:** open.

## 5. What does cooking mode do about allergy warnings?

From the autopilot question (cooking mode).

**Decision:** leave it to the two features that make warnings. Cooking mode shows none itself. The plan rows "Food rules per user and group" and "Allergen and diet icons" now say their warnings or icons also show in cooking mode. Roel, 2026-12-08 18:56.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Leave to those features (chosen)** | No warnings in this feature. No API change. | Cooking mode shows no warning until one of those features is built. |
| Show allergens now | Send each ingredient's allergen flags with the recipe and show the recipe's allergens ("Contains: milk, peanuts") on the recipe page and on every cooking-mode screen. | Pulls part of "Allergen and diet icons" into this feature. The seed list's allergen labels were not checked yet. |
| Wait for warnings | Hold cooking mode until one of those features has built warnings. | Cooking mode is delayed. |

**Why:** at that time the app showed no allergy warning anywhere, and the recipe API sent no allergens. Source: the cooking mode note, Decisions. (The food rules feature later built warnings, see records 35 to 45.)

**Reversible?** Yes: the warnings are added by the other features.

**Review:** open.

## 6. Can a cook tick off a step in cooking mode?

From the autopilot question (cooking mode).

**Decision:** no step ticks for now. Only the place is kept (you are on step 5); ingredients still get ticks. Kept as a later improvement, with room left for it in the design. Roel, 2026-12-08 18:56. His words: "Don't go with ticks for now, but keep it open as a future improvement".

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **No step ticks (chosen)** | Only the place is kept. | Simplest, but the plan asked for steps to tick off. |
| Own checkbox | A big "Step done" checkbox on each step screen, apart from Next. | Moving on doesn't tick, so a step that still runs (rice on its timer) stays open. Two taps to tick and move on. |
| Done ticks and moves on | One big "Done, next" button ticks the step and opens the next. | One tap per step, but easy to tick a step that still runs. |

**Why:** Roel's call. Source: the cooking mode note, Decisions.

**Reversible?** Yes: it was kept open as a future improvement.

**Review:** open.

## 7. Does cooking mode keep the screen on, and for how long?

From the autopilot question (cooking mode).

**Decision:** the screen is held on while cooking mode is open. It is let go after 30 minutes without a touch, unless a running timer that ends within the hour needs it. The next touch takes it again. Roel, 2026-12-08 18:56.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Off after 30 min idle (chosen)** | As in the decision. | A cook who walks away does not drain the battery all day. |
| Always while open | Held as long as cooking mode is open and visible. | Simplest. A phone left on the counter stays lit until cooking mode is closed or the battery runs out. |
| Only with a timer | No extra hold: the screen stays on only while a timer runs. | Does not meet the plan's "screen kept on". |

**Why:** the recommended option, chosen by Roel. Source: the cooking mode note, Decisions.

**Reversible?** Not recorded. One caveat: it is not proven on an iPhone (check 6 in the Apple device checks).

**Review:** open.

## 8. Is the cooking mode mockup the design to build?

From the autopilot question (cooking mode).

**Decision:** yes, as drawn, but with the step tick removed from the step screens and the tick icons in the steps overview changed to step numbers. Roel, 2026-12-08 18:56 (mockup changed 18:59).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Approved as drawn (chosen)** | Build it this way. Small layout calls are made in the build and logged in the note. | The drawn step tick had to go, to match record 6. |
| Comments on the mockup | Roel leaves comments first; the design waits and the mockup changes. | Slower. |
| Build, steer on the PR | Build now; Roel looks at the PR's screenshots and steers there. | Changes come after the build. |

**Why:** the mockup shows five screens ("Start cooking" button, ingredients with checkboxes, a step in large text with its timer, a ticked step, the steps overview with "Finish cooking"). Source: the cooking mode note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 9. How long is the cook's place kept?

From a note line (cooking mode).

**Decision:** the place and the ingredient ticks are kept on the device, per recipe. They are dropped after 24 hours or when the recipe changed. Claude, 2026-12-08.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** a phone may close a background app or tab to free memory, and a cook who answers a call should not lose their place. Yesterday's place should not come back today. Source: the cooking mode note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 10. What does the phone's Back button do in cooking mode?

From a note line (cooking mode).

**Decision:** Back returns to the recipe page. Moving between screens adds no extra history entry. Roel, 2026-12-08 20:03, which replaced the build's first choice (replace the address). The no-extra-entry part is Claude, 2026-12-08.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Back returns to the recipe page (chosen)** | "Start cooking" adds one history entry; Close goes back by one. | After a reload, Close leaves the recipe page twice in the history (checked, accepted). |
| One history entry per step | Each step screen is its own page in the history. | Leaving a 20-step recipe would take 20 presses of Back. |
| Replace the address | Cooking mode replaces the recipe page's entry. | Chosen first by the build, then replaced by Roel's call. Its trade-off is not recorded. |

**Why:** source: the cooking mode note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 11. How does a cook move between steps by touch?

From a note line (cooking mode).

**Decision:** swipe left for Next, swipe right for Back, anywhere on the cooking screen. The steps overview ignores swipes. While the page is zoomed in by pinching, a sideways drag is not a swipe, so the cook can still pan along the text (added after the first review round). Roel, 2026-12-08 20:03.

**Alternatives:** not recorded, to fill in with Roel. The note names one thing tried and dropped: a CSS rule to block panning, because it blocked panning along zoomed text.

**Why:** source: the cooking mode note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 12. How does a first-time cook learn about the swipe?

From a note line (cooking mode).

**Decision:** small arrows that pulse, not a text popup. They show each time cooking mode opens (3 pulses in the first 3 seconds, within the 5 seconds of WCAG 2.2.2). A screen reader gets the same sentence as hidden text. No arrows on a device with a mouse (a mouse cannot swipe). Roel, 2026-12-08 21:10.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Pulsing arrows (chosen)** | As in the decision. | One glance, no reading with messy hands, no tap, no space. A first-time cook may not read a pulsing arrow as "swipe". |
| Text popup | A sentence that says swipe. | Better for a first-time cook, but it would cover the step or need a dismiss. |

**Why:** the arrows cost nothing and a cook who forgot the swipe sees them again. Source: the cooking mode note, Decisions (R15).

**Reversible?** Not recorded.

**Review:** open.

## 13. Which servings does cooking mode use?

From a note line (cooking mode).

**Decision:** the servings picked at "Start cooking" win over the servings of a kept place. There is no servings stepper inside cooking mode. Claude, 2026-12-08.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** not recorded beyond "build choice". A known limit, accepted after review on 2026-12-09 (who accepted: not recorded): if the recipe is saved between opening its page and tapping "Start cooking", the servings picked on the page are lost and the recipe's own yield shows. It needs an edit to the same recipe on the same device, so no rule was added for it. Source: the cooking mode note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 14. What does the filter do about "My groups"?

From the autopilot question (search box and filters).

**Decision:** leave it out now. The filter has Everyone, Mine and One cook. The Groups feature adds "My groups" once groups exist. Roel, 2026-12-08 21:42.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Leave it out now (chosen)** | Build Everyone, Mine and One cook. | Keeps the work at size S. The filter is not complete until Groups is built. |
| Wait for Groups | Hold the whole feature until the Groups row is designed and built. | The filter ships complete, but later. |
| Build groups here | Add a minimal group table (name and members, no food rules) and "My groups". | Grows the work from S to about M and overlaps the Groups row. |

**Why:** at that time groups did not exist: the plan row "Groups" was Not started and the database had no group table. Source: the search and filters note, Decisions.

**Reversible?** Yes: Groups adds the option later.

**Review:** open.

## 15. Where do the filters show on the start screen?

From the autopilot question (search box and filters).

**Decision:** a panel that opens under the search row, as drawn in the mockup (4 phone screens: search with results, panel open, chips for active filters, "No recipes match"). Not a separate page and not a pop-up window. Roel approved the mockup, 2026-12-08 21:42. Claude designed it, 21:34.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Panel under the search row (chosen)** | The panel pushes the list down. Results show right below it. | No pop-up and no focus trap. |
| Filters on their own page | The Filters button opens a page with the same controls and a "Show n recipes" button back to the list. | Not recorded beyond the description. |

**Why:** the results show right under the filters. A pop-up window was also rejected, as it needs a focus trap. Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 16. Does the search run on the server or in the browser?

From a note line (search box and filters).

**Decision:** on the server, as a query on the recipe list. Claude, 2026-12-08 21:38.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **On the server (chosen)** | A plain database query, as the plan says. | Needs a connection. |
| In the browser | Filter the list that is already stored on the phone. | Works offline, but needs every recipe's ingredient ids in the stored text, read before the first screen shows: a slower start. |

**Why:** the plan says "a plain database query", and its speed budgets name API timings and indexes. Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 17. Must a recipe match every search word?

From a note line (search box and filters).

**Decision:** every word must match, each in the recipe name or in any ingredient. Name matches come first. Claude, 2026-12-08 21:38.

**Alternatives:** not recorded, to fill in with Roel. The note says only that "kip curry" then narrows the result instead of widening it.

**Why:** it is the usual search behaviour. Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 18. How is the typed text split into words?

From a note line (search box and filters).

**Decision:** the text is split into words of letters and digits, and every other character ends a word. So "kip, curry" and "kip,curry" both find kip and curry. A text with no words (for example "%%") is no search and lists everything. Case, accents, extra spaces, tabs and non-breaking spaces are ignored. Roel, 2026-12-09: trim punctuation, assume users slip, handle the cheap slips.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Split at every non-letter (chosen)** | As in the decision. | Covers a slip with a space and a slip without one. |
| Trim only the ends of each space-separated word | "kip," becomes "kip". | "kip,curry" (no space) stays one word, and that slip is common. |
| Fuzzy matching, spelling correction, stemming | Not added. | Roel asked to be told before any such thing is built. They are listed for him in the note. |

**Why:** each word is part of the typed text, so whatever the old search found, the new one still finds. Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 19. How many words of a search count?

From a note line (search box and filters).

**Decision:** at most 10 different words count. Claude, 2026-12-09.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** each word adds a condition to the query. 41 one- and two-letter words took 87 ms at most on 2000 recipes (test kit, 2026-12-09), under the 100 ms budget but close. A 100-character text of 50 comma-separated letters took 36.7 ms at most (same kit, 2026-12-09). Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 20. Do plurals count in a search?

From a note line (search box and filters).

**Decision:** yes, plurals match. Claude, 2026-12-08 21:38. How it is done (a database change with the seed's plurals, or matching the small catalogue in memory) was left to the plan.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** Dutch searches often use the plural ("tomaten"). Source: the search and filters note, Decisions (R2).

**Reversible?** Not recorded.

**Review:** open.

## 21. How does the ingredient filter work?

From a note line (search box and filters).

**Decision:** the picker offers catalogue ingredients only. "Must have" means all the picked ingredients, and "leave out" means none of the picked ones. Words typed in the search box cover word matches. Roel's plan text (the plan says "required or excluded with a picker").

**Alternatives:** not recorded, to fill in with Roel.

**Why:** source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 22. Which "ready in" limits can a cook pick?

From a note line (search box and filters).

**Decision:** steps of 15, 30, 45 and 60 minutes. A recipe with no ready-in time is left out when a limit is set. Claude, 2026-12-08 21:38.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** a recipe without a ready-in time can't be shown to fit. The plan's later "quick (30 min or less)" tag fits these steps. Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 23. How long do the search and filters last?

From a note line (search box and filters).

**Decision:** for the app session only. They start empty at a new start. They are kept inside the app, not in the web address. Claude, 2026-12-08 21:38 (R10).

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Session only, kept in the app (chosen)** | As in the decision. | Nothing is remembered after a restart. |
| Keep it in the web address | Not recorded beyond the name. | The note says the chosen way needs no address parsing, and the chip names need no ingredient lookup on a restored address. |
| Remembered start view | A separate plan row. | Not part of this feature. |

**Why:** source: the search and filters note, Decisions.

**Reversible?** Yes: the "Remembered start view" row is planned separately.

**Review:** open.

## 24. Who is in the "One cook" list?

From a note line (search box and filters).

**Decision:** members with at least one published recipe. Not the person using the app (who has "Mine"), and not members who left (their names are gone). Claude, 2026-12-08 21:38.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 25. Can "Mine" and "One cook" be combined?

From a note line (search box and filters).

**Decision:** no. One choice sets whose recipes show: mine, or one other cook. Claude, 2026-12-08 21:46.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** not recorded beyond the technical choice of one setting for both. Source: the search and filters note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 26. Does the shopping list sort by supermarket section?

From the autopilot question (shopping list).

**Decision:** yes, in this feature, in the built-in section order. The plan's separate row for sorting is taken into this feature. Staples (salt, oils, spices) show below the list as "You'll also need: ... Check you have them", are not exported, and a tap moves one onto the list. Each member's own section order stays for later. Roel, 2026-12-10 08:58.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Include, default order (chosen)** | As in the decision. | Adds only screen work: the catalogue already holds sections (13 in use) and staples (31) for all 206 seed ingredients, so there is no database change. |
| Include, with own order | Same, plus a section order per member (a new column and a screen to reorder). | Makes the feature about twice as big. |
| Sum only | Lines in alphabetical order, staples on the list like any other ingredient. | The section row stays Not started for a later feature. |

**Why:** the catalogue already has the data. Source: the shopping list note, Decisions.

**Reversible?** Yes: the member's own order can be added later.

**Review:** open.

## 27. Where is the list of picked recipes kept?

From the autopilot question (shopping list).

**Decision:** on the device, in the browser's storage, like the place in cooking mode. It survives a reload and a restart, and is forgotten at sign-out. Each device has its own list, and a partner's list is separate. Roel, 2026-12-10 08:58.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **On the device (chosen)** | As in the decision. | No database change and no API. A phone and a PC do not share a list. |
| On the server, per member | A new table and API. | The same list on phone and PC. More code and a database change. The week plan may later want its own server-side store anyway. |

**Why:** it needs no migration and no API. Source: the shopping list note, Decisions.

**Reversible?** Yes, with more work: a server store would need a new table and API.

**Review:** open.

## 28. How do recipes get onto the shopping list?

From the autopilot question (shopping list).

**Decision:** with an "Add to shopping list" button on the recipe page, next to Print and Share, at the servings shown. The list page sits behind a cart button in the header with a count. There the servings change or a recipe is removed. Roel, 2026-12-10 08:58.

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Button on the recipe page (chosen)** | As in the decision. | One recipe at a time. |
| Also tick on the recipe list | The button, plus a select mode on the recipe list to add several recipes at their own yield in one go. | More screen work on the busiest screen. |

**Why:** source: the shopping list note, Decisions.

**Reversible?** Yes: the select mode can be added later.

**Review:** open.

## 29. Does the list use a recipe's variation?

From a note line (shopping list). Who: not recorded; the note is dated 2026-12-10.

**Decision:** no. The list sums the recipe as written. On a variation page the button adds the base recipe and says so: "The list uses the recipe as written, not the variation."

**Alternatives:** not recorded, to fill in with Roel. The earlier plan said the list follows the picked variation.

**Why:** Roel's note says to keep this feature independent of the variations feature (#42). The summing takes plain lines, so whichever of the two features merges second feeds it the picked variation's lines (a follow-up of one call site). Source: the shopping list note, Decisions.

**Reversible?** Yes: a follow-up of one call site, and the pick must then store a variation.

**Review:** open.

## 30. How is a total amount written?

From a note line (shopping list). Build decision, 2026-12-10 09:05 (the note does not name who; the build chat is Claude).

**Decision:** grams turn into kg from 1000 g and millilitres into l from 1000 ml, rounded to 0.01 (10 g). Counts and spoons show quarters as fractions. A line starts with the count when there is one ("3 onions + 100 g", "500 g chicken + 2 tbsp").

**Alternatives:** not recorded, to fill in with Roel.

**Why:** not recorded. Source: the shopping list note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 31. Do different spoon units add up?

From a note line (shopping list).

**Decision:** no. 1 tbsp and 1 tsp stay two amounts. Who: not recorded; the note is dated 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel. The plan says units that don't add up stay side by side.

**Why:** spoons are rarely bought by the spoon. Source: the shopping list note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 32. Can the shopping list be ticked off?

From a note line (shopping list).

**Decision:** no. The list keeps no ticks, because it leaves the app. Who: not recorded; the note is dated 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** "In-app list as the main shopping list" is Won't in the plan. Source: the shopping list note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 33. What does a line on the list show?

From a note line (shopping list).

**Decision:** amount, unit and name only. The ingredient's own section ("for the sauce") and note ("finely chopped") stay off the list. An ingredient a member typed in (not in the catalogue) shows under "Other". Who: not recorded; the note is dated 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the plan's example lines carry only amount, unit and name. A typed ingredient has no section. Source: the shopping list note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 34. What if an ingredient has no staple label?

From a note line (shopping list).

**Decision:** it counts as not a staple, so it stays on the list. Who: not recorded; the note is dated 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** an unknown label must not hide an ingredient from the list. Source: the shopping list note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 35. What does a diet setting do in food rules?

From the autopilot question (food rules).

**Decision:** a diet setting (none, vegetarian or vegan) on the food rules page, and a fitting variation is picked automatically. Vegetarian warns about meat and fish, vegan also about the rest. When the original recipe breaks the diet or an allergen rule and the recipe has a variation with the matching code (Vegan, Vegetarian, Gluten free, Dairy free), the page opens in that variation with a line "Shown as {name} for your food rules". The picker switches back, and a link that names a variation still wins. Roel, 2026-12-10 (answer "Diet").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Diet + pick a fitting variation (chosen)** | As in the decision. | The page may open in a variation the cook did not pick; the line says so. |
| Diet setting, warnings only | The diet setting warns and filters like an avoid rule, but the page always opens at Original. | Auto-apply waits for the Swaps row. |
| No diet setting now | Only rules on an ingredient or an allergen. | A vegetarian adds rules by hand; the diet setting comes later with swaps. |

**Why:** recipes already know their diet from the catalogue, and the author's variations carry a code. The contributed variations design proposed moving "auto-apply a fitting variation" into this feature. Source: the food rules note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 36. What does a "dislike" rule do?

From the autopilot question (food rules).

**Decision:** a quiet note. Both kinds of rule are stored. A disliked ingredient gets a quiet mark on the recipe page and in cooking mode ("You don't like mushrooms"), with no strike-through, and the filter ignores it. Ranking by dislikes comes with "Who's eating". Roel, 2026-12-10 (answer "Dislike").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **A quiet note (chosen)** | As in the decision. | A dislike does not change the recipe list yet. |
| Avoid only for now | Only avoid rules. Dislike is added when "Who's eating" can rank by it. | No dislike rule until then. |
| Same as avoid | One kind of rule: every rule warns, strikes through and counts for the filter. | A dislike would look as strong as an allergy. |

**Why:** ranking exists only once "Who's eating" suggestions are built (Could, Not started). Source: the food rules note, Decisions.

**Reversible?** Yes: ranking by dislikes comes with "Who's eating".

**Review:** open.

## 37. What happens with an ingredient that has no allergen or diet labels?

From the autopilot question (food rules).

**Decision:** warn with "check", and keep the recipe in the filter. The recipe page and cooking mode show "Check {name}: no allergen labels yet". The "fits my food rules" filter hides only known conflicts, and its help text says unlabelled ingredients are not checked. Roel, 2026-12-10 (answer "No labels").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Warn "check", filter keeps it (chosen)** | As in the decision. | An unlabelled ingredient can stay in a filtered list. |
| Warn "check", filter hides it | Same warning, but the filter also hides a recipe with an unlabelled ingredient. | Safer for allergies, but new recipes with a new ingredient drop out of the filtered list until someone labels it. |
| Ignore unlabelled | Only known labels count; no extra warning. | Warnings are only as good as the labels. |

**Why:** a new ingredient typed in by a member has no labels until someone sets them. All 206 seed ingredients are labelled (81 with an allergen, 125 with none, none unknown, measured on a migrated database), so a "check" comes from an ingredient a member added. Roel still checks the seed's allergen labels after the merge, at his wish. Source: the food rules note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 38. How do food rules show on the recipe list?

From the autopilot question (food rules).

**Decision:** a recipe that breaks an avoid rule or the diet gets a small warning icon with text on its list card. A "Fits my food rules" switch in Filters hides those recipes. It is off at each start, like the other filters. The switch shows only when the member has an avoid rule. Roel, 2026-12-10 (answer "List").

**Alternatives**

| Option | What it is | Trade-off |
|---|---|---|
| **Mark + optional filter (chosen)** | As in the decision. | Conflicting recipes stay visible unless the member turns the switch on. |
| Filter only | No mark on the cards; the switch in Filters, off at each start. | No warning on the cards. |
| Filter on by default | For a member with rules, the list starts with the filter on, shown as a chip that can be removed. | Conflicting recipes are out of sight until it is turned off. |

**Why:** filters on the recipe list last for the app session only (record 23). Source: the food rules note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 39. Are food rules per member or per group?

From a note line (food rules).

**Decision:** per member only. Group rules come with the Groups row. Roel, through the autopilot notes, 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** no group exists in the code yet. Source: the food rules note, Decisions.

**Reversible?** Yes: group rules are planned with the Groups row.

**Review:** open.

## 40. What is left out of food rules for now?

From a note line (food rules). Who: not recorded; the note is dated 2026-12-10.

**Decision:** three things are left out.

- A maximum spice level: recipes have no spice level yet (the Tags row is Not started).
- Swaps, and "check the label" for mixed products: the catalogue has neither, so they go with the Swaps row.
- Rules on the share page: it has no member.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** each needs data or a feature that does not exist yet. Source: the food rules note, Decisions.

**Reversible?** Yes for the first two: they are planned with the Tags and Swaps rows.

**Review:** open.

## 41. Which status wins when an ingredient has more than one?

From a note line (food rules).

**Decision:** Avoid beats Check, and Check beats Dislike. Claude, 2026-12-10.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** health before taste. Source: the food rules note, build decisions.

**Reversible?** Not recorded.

**Review:** open.

## 42. How wide does a rule on one ingredient match?

From a note line (food rules). Who: not recorded; the note is dated 2026-12-10.

**Decision:** an ingredient rule matches that one catalogue ingredient only. Wider matches come from the allergen rules and the diet.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** not recorded. Source: the food rules note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 43. Which variations can open on their own for a member?

From a note line (food rules).

**Decision:** only the author's variations, never a variation another member contributed. Source: a review of the branch on 2026-12-10 (the note does not name who decided).

**Alternatives:** not recorded, to fill in with Roel.

**Why:** the author did not make a contributed variation, and nobody checked its allergen fit. Source: the food rules note, change decisions (2026-12-10 23:50).

**Reversible?** Not recorded.

**Review:** open.

## 44. When is a member's pick of "Original" forgotten?

From a note line (food rules). Claude, 2026-12-10.

**Decision:** a pick of Original is kept in memory until the member picks a variation, opens or saves the food rules page, or the session ends. A pick of a variation is not kept, because the web address holds it. Removing one's own contributed variation keeps Original for that recipe, as picking Original does.

**Alternatives:** not recorded, to fill in with Roel.

**Why:** without it, cooking mode and timers would reopen the variation the member left. ⚠️ UNCERTAIN: whether Roel wants a removal not to count as a pick of Original (requires human review). Source: the food rules note, Decisions.

**Reversible?** Not recorded.

**Review:** open.

## 45. Does the shopping list show food rule marks?

From a note line (food rules). Who: not recorded; the note is dated 2026-12-10 (change round, 21:19).

**Decision:** no. The shopping list shows no food rule marks and sums the recipe as written, also after an automatic variation. It is documented.

**Alternatives:** not recorded, to fill in with Roel. The note lists one idea as "seen nearby": the shopping page could mark avoided lines. Its scope is for Roel to decide.

**Why:** not recorded beyond the above. Source: the food rules note, change decisions (2026-12-10 21:19).

**Reversible?** Yes, it is a possible follow-up.

**Review:** open.
