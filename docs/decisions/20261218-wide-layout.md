# Wide layout

Source: the features "Browser and tablet view" (records 1 to 5) and "Wide layout for the admin pages" (records 6 to 9), on 2026-12-18, and "Recipe page: info icon, wide-screen steps, Add a variation, Make it popup width" (records 10 and 11), on 2026-12-20, and "Top bar: logo and icons limited to the page width on big screens" (records 12 and 13), on 2026-12-21, and the project notes of 2026-12-07 (record 14), and "Wide layout for the other pages" (records 15 to 18), on 2026-12-23 and 2026-12-24, and "Wide screens: home list and buttons written out" (records 19 to 24), on 2027-01-01 and 2027-01-02. Only Roel's decisions are here. The page that describes the result is [Wide layout](../features/wide-layout.md).

## 1. Which screens get a wide layout?

**Decision:** the recipe page, cooking mode, Home and Find (Roel, 2026-12-18).

**Alternatives**
- **Recipe page, cooking mode, Home and Find (chosen):** the ingredients left and the steps right, the ingredients beside the step in cooking mode, the cards in a grid on Home and Find. Every other page keeps the 640 px column.
- Also the week plan and shopping list: they read well as lists, so they wait.

**Why:** these screens waste a wide screen, and cooking mode makes the cook swipe between ingredients and steps. **Undo:** easy: CSS and markup hooks.

**Replaces** [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part.

**Replaced by** [records 6 to 8](#6-how-does-the-admin-ingredients-page-use-a-wide-screen) (2026-12-18), in part: the admin pages, and [records 15](#15-how-does-the-week-plan-use-a-wide-screen) to [17](#17-how-do-account-settings-food-rules-and-groups-use-a-wide-screen) (2026-12-23), in part: seven more pages.

**Replaced by** [record 19](#19-what-changes-on-a-wide-screen) (2027-01-01) and [record 20](#20-what-goes-in-homes-sidebar) (2027-01-02), in part: Home, Find and Offers use rows and a sidebar.

## 2. From what screen size does the wide layout start?

**Decision:** a window at least 840 px wide and 480 px tall (Roel, 2026-12-18).

**Alternatives**
- **840 px wide and 480 px tall (chosen):** Android's "expanded" width. A phone turned sideways is too low (under 480 px) and keeps the phone layout. One breakpoint.
- 600 px wide: a portrait tablet gets two columns too, and the ingredients column is about 200 px.
- Two steps, 600 px for the Home grid and 840 px for the two columns: the best fit, with twice the layouts to check.

**Why:** one number, and room for two columns. **Undo:** change one number in `css/wide-layout.css`.

## 3. How is a foldable handled?

**Decision:** by window size only (Roel, 2026-12-18).

**Alternatives**
- **Size only (chosen):** folded gets the phone layout, unfolded gets what its size gets, live on fold and unfold. No extra code.
- Split at the hinge with the Viewport Segments API: Chrome and Edge 138 and later only, not Firefox, and it needs a real foldable to test.
- Leave foldables out: the layout would still follow their size, but nobody would check it.

**Why:** no code beyond the media query. **Undo:** easy.

## 4. Does the top bar change on a wide screen?

**Decision:** no, it stays as it is (Roel, 2026-12-18).

**Alternatives**
- **Keep it (chosen):** the logo and three buttons.
- A side bar with Home, Find, Week plan, Shopping list and Settings: a second navigation to build and keep working with Back.
- Words next to the icons.

**Why:** there are only three top-level buttons. **Undo:** nothing to undo.

**Replaced by** [record 12](#12-how-wide-are-the-top-bars-logo-and-buttons-on-a-big-screen) (2026-12-21), in part: the bar keeps its contents, but the logo and buttons keep to the 72rem width on a big screen.

**Replaced by** [record 23](#23-does-the-top-bar-show-words) (2027-01-02), in part: Week plan, Shopping list and Account show their words on a wide screen.

## 5. Is there a real tablet or foldable to check on?

**Decision:** yes, an Android tablet (Roel, 2026-12-18).

**Alternatives**
- **An Android tablet (chosen):** browser checks as planned, plus a short check list in the pull request for Roel to try after the merge.
- Browser sizes only.
- A foldable.

**Why:** a real device in the kitchen shows what a window size cannot, such as touch and the swipe hint. **Undo:** drop the check list.

## 6. How does the admin Ingredients page use a wide screen?

**Decision:** the list beside the edit form (Roel, 2026-12-18), from the autopilot question.

**Alternatives**
- **List beside the form (chosen):** the list is a third, the form of the picked row two thirds and stays in view. The form moves out of its row, so it takes more code than CSS.
- Rows in two columns, the open row across the full width (recommended: CSS only).
- One column, with only a wider form.

**Why:** the form stays in view next to a long list. **Undo:** medium: the page code and CSS.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, and [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part.

## 7. How does the admin Swaps page use a wide screen?

**Decision:** "Add a swap" on the left, the groups on the right (Roel, 2026-12-18), from the autopilot question.

**Alternatives**
- **Form left, groups right (chosen, recommended):** the same split as the recipe page; the form stays in view.
- The form on top, the groups two across.
- Keep the 640 px column.

**Why:** the same split as the other wide pages. **Undo:** easy: CSS.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, and [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part.

## 8. How does the admin People page use a wide screen?

**Decision:** "Invite someone" on the left, the invites and members as cards two across on the right (Roel, 2026-12-18), from the autopilot question.

**Alternatives**
- **Form left, cards right (chosen, recommended):** the same split as Swaps.
- The form on top, the cards three across.
- Keep the 640 px column.

**Why:** the same split as Swaps. **Undo:** easy: CSS.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, and [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part.

## 9. Do the other pages get the wide layout now?

**Decision:** no, later, as an idea in the product plan (Roel, 2026-12-18), from the autopilot question. This covers the Account, groups, food rules, settings, week plan and shopping list pages.

**Alternatives**
- **Later, with an idea in the plan (chosen, recommended).**
- Later, with no entry.
- The Account and groups pages now.
- All of them now.

**Why:** keeps this change small. **Undo:** easy.

**Replaced by** [record 15](#15-how-does-the-week-plan-use-a-wide-screen), [16](#16-how-do-the-shop-sections-stand-on-a-wide-shopping-list) and [17](#17-how-do-account-settings-food-rules-and-groups-use-a-wide-screen) (2026-12-23), and [record 28 of Groups](20261214-groups.md#28-where-does-add-people-stand-on-a-groups-page): these pages get the wide layout now.

## 10. Where do the wide steps start?

**Decision:** neither under the Variation picker nor under the tiles: even higher, on the same level as the tiles (Roel, 2026-12-20, from the autopilot question, round 1).

**Alternatives**
- **On the same level as the tiles (chosen):** Start at the far right of the tile row, with the Variation picker between.
- A: the steps under the Variation picker.
- B: the steps under the tiles.

**Why:** the empty space above the steps goes. **Undo:** easy, client only.

## 11. Which wide layout: C1 or C2?

**Decision:** C2: one row of the tiles, the Variation picker and Start; under it the left column (pills, nutrition, notices, ingredients) beside the steps from the pills' height; Variation and Start move above the pills and nutrition in the page order, also on the phone (Roel, 2026-12-20, from the autopilot question, round 2).

**Alternatives**
- **C2 (chosen):** the ingredients about 140 px higher, the steps about 120 px lower than C1.
- C1: the steps start at the tiles; the left column holds tiles, pills, nutrition, Variation, Start, ingredients; phone and order unchanged.

**Why:** the steps sit higher and the row reads left to right. **Undo:** easy, client only.

**Replaced by** [record 22](#22-are-the-recipe-actions-written-out-on-a-wide-screen) (2027-01-02), in part: Start and Cooked move to the wide head's action column.

## 12. How wide are the top bar's logo and buttons on a big screen?

**Decision:** one width, 72rem, on every page, on a window wider than 74rem, with the phone's offsets (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **One width, 72rem (chosen):** they never move between pages, the start screen's logo cannot jump, one CSS rule; on a 40rem page the logo sits 256 px and the last button 264 px outside the column.
- Follow each page, 40rem or 72rem: lines up with every page, but jumps 256 px between the two kinds of page and can jump once at the start.

**Why:** on a big screen the logo and icons sat far from the content. **Undo:** easy, CSS only.

**Replaces** [record 4](#4-does-the-top-bar-change-on-a-wide-screen) in part: the logo's and buttons' width changes; and [record 2 of App logo](20261214-app-logo.md#2-where-does-the-logo-sit-in-the-top-bar) in part: on a window wider than 74rem the logo keeps to the 72rem width instead of 16 px from the window's edge.

## 13. Do the update, install and retry banners keep to the same width?

**Decision:** yes, the same 72rem as the top bar; their coloured background stays the full width (Roel, 2026-12-21, from the autopilot question).

**Alternatives**
- **Same width as the top bar (chosen):** the top of the screen lines up.
- No, only the top bar.

**Why:** the banners sit directly under the top bar. **Undo:** easy, CSS only.

## 14. How are the app pages laid out on a wide screen?

**Decision:** a centred column of at most 640 px for every app page; text stays left-aligned (Roel, 2026-12-07).

**Alternatives**
- **Centred column, all pages (chosen):** a phone looks the same as now; later pages such as recipes get the same readable width.
- Centre only the About block: Start times and Not found stay on the left.
- Centre the text too: the label and value columns lose their straight left edge.

**Why:** one readable width for all pages. **Undo:** easy.

**Replaced by** [record 1](#1-which-screens-get-a-wide-layout) and [records 6](#6-how-does-the-admin-ingredients-page-use-a-wide-screen) to [8](#8-how-does-the-admin-people-page-use-a-wide-screen) (2026-12-18), in part, and [records 15](#15-how-does-the-week-plan-use-a-wide-screen) to [17](#17-how-do-account-settings-food-rules-and-groups-use-a-wide-screen) (2026-12-23), in part: those pages go to 72rem from 840 x 480 px. The others keep the 640 px column.

## 15. How does the week plan use a wide screen?

**Decision:** the seven day cards in a grid of at least 15rem a card, four across at 1152 px and three at 840 px (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Day cards in a grid (chosen):** the cards keep their look, with room for names and the freshness warning.
- Seven columns from 1100 px, about 158 px a day: every day in view at once, but the cards get cramped.

**Why:** more of the plan on one screen without losing what a card shows. **Undo:** easy, CSS only.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, [record 9](#9-do-the-other-pages-get-the-wide-layout-now), in part, and [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part: the week plan gets the wide layout now.

## 16. How do the shop sections stand on a wide shopping list?

**Decision:** a grid of at least 18rem a section, two across where they fit (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Two across (chosen):** more of the list on one screen (1025 px high in the mockup), with an empty spot beside a short section.
- One column, wide lines: no empty spots, but 1193 px high in the mockup.

**Why:** more of the list on one screen. **Undo:** easy, CSS only.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, [record 9](#9-do-the-other-pages-get-the-wide-layout-now), in part, and [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part: the shopping list gets the wide layout now.

## 17. How do Account, Settings, Food rules and Groups use a wide screen?

**Decision:** two equal columns with a gap of 2.5rem (Roel, 2026-12-23, from the autopilot question).

**Alternatives**
- **Two equal columns (chosen):** Look and the allergens need the room.
- A third and two thirds, as the admin pages: the left column is then about 370 px.

**Why:** the left column keeps enough room for the settings and the allergen lists. **Undo:** easy, CSS and wrappers.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, [record 9](#9-do-the-other-pages-get-the-wide-layout-now), in part, and [record 14](#14-how-are-the-app-pages-laid-out-on-a-wide-screen), in part: these pages get the wide layout now.

## 18. What is the test of the group page's order named?

**Decision:** `GroupPage_PutsAddPeopleRightAfterThePeople` stays (Roel, 2026-12-24, from the autopilot question).

**Alternatives**
- **Keep it (chosen):** plain words, no requirement number, names the move of "Add people".
- `GroupPage_PutsAddPeopleBeforeTheOthersFoodRules`: names the check that fails on the old order, in markup wording.
- `GroupPage_PutsTheSectionsInOrder_AddPeopleRightAfterThePeople`: names all the test checks, but it is long.

**Why:** it says what changed in the page's own words. **Undo:** easy, one rename.

## 19. What changes on a wide screen?

**Decision:** recipe lists become rows and direct actions get their words where space allows (Roel, 2027-01-01, from his note).

**Alternatives**
- No other options were weighed: Roel's wish.

**Why:** tiles and menus hide content while a wide window has empty space. The type picker also shows all types instead of "…". **Undo:** easy, client only.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), in part, and [record 16 of Search and filters](20261208-search-and-filters.md#16-how-many-lines-does-the-type-row-show), in part: the card grid and the measured type rows on wide screens.

## 20. What goes in Home's sidebar?

**Decision:** option B: search, All / Mine / Others, Sort, Who's eating, and Type, Ready in and Diet open; the rest stays behind More filters (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **B (chosen):** the frequent filters need one click; the sidebar needs more code.
- A: the same controls behind one Filters button (recommended): shorter to build, but one more click for Type, Ready in and Diet.

**Why:** the frequent filters stay in view without mounting the lazy filter panel. **Undo:** medium, client only.

**Replaces** [record 1](#1-which-screens-get-a-wide-layout), [record 2 of Sheets](20261222-sheets.md#2-how-do-filters-sort-and-whos-eating-open-on-a-pc) and [record 17 of Pins and sorting](20261213-pins-and-sorting.md#17-which-control-replaces-the-three-chips), in part: the wide grid, card and stepping button.

## 21. Where does Offers go?

**Decision:** beside Recipes in Home's title row, not in the sidebar (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **Beside Recipes (chosen):** it opens another page, so it stays with New recipe and Find recipes.
- In the sidebar: it would sit with the controls that filter this page.

**Why:** Offers opens `/offers`; it does not filter Home. **Undo:** easy.

## 22. Are the recipe actions written out on a wide screen?

**Decision:** option B: a column beside the photo, and rows under the description without a photo (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **B (chosen, recommended):** it uses the empty space and Start is in view.
- A: in the top row beside Back: it stays in view, but needs two lines or more and leaves the photo's space empty.

**Why:** the prominent actions no longer hide behind "+" and "…". **Undo:** easy, client only.

**Replaces** [record 11](#11-which-wide-layout-c1-or-c2), in part, and [record 10](20261210-navigation.md#10-how-does-the-recipe-pages-top-row-fit-share-print-and-pin), [11](20261210-navigation.md#11-where-does-the-edit-button-sit-on-the-recipe-page) and [15](20261210-navigation.md#15-where-do-add-to-shopping-list-and-add-to-week-plan-go-on-the-recipe-page) of Navigation, in part: the wide tiles row, "+", Edit and More.

## 23. Does the top bar show words?

**Decision:** yes: Week plan, Shopping list and Account, with their count badges (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **Words (chosen, recommended):** there is room, also in Dutch at 840 px.
- Icons only: less width, but the actions stay hidden behind symbols.

**Why:** the wide top bar has space. **Undo:** easy.

**Replaces** [record 4](#4-does-the-top-bar-change-on-a-wide-screen), in part: its contents on wide screens.

## 24. Which other icon buttons get words?

**Decision:** page-level ones only: Statistics, the editor's Delete recipe and Edit on your own note (Roel, 2027-01-02, from the autopilot question).

**Alternatives**
- **Page-level only (chosen, recommended):** these have room.
- Also pencils and bins in lists: words on every row crowd the lists.
- None: keeps every icon-only button.

**Why:** repeated row icons stay compact. **Undo:** easy.

**Replaces** [record 1 of Buttons and focus](20261213-buttons-and-focus.md#1-what-does-the-delete-button-in-the-top-row-look-like) and [record 1 of Cooking statistics](20261223-cooking-statistics.md#1-what-does-the-statistics-page-show-and-how-is-it-opened), in part: those two buttons on wide screens.
