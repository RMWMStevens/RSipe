# Back and quitting

What the phone's Back does, the question before the installed app closes, and where a recipe's back button goes. The behaviour is on [Back and quitting](../features/back-and-quitting.md).

## 1. What do the tabs do to Back?

**Decision:** each tab starts again, so Back then ends on the start screen, always (Roel, 2026-12-25, own words: "the bottom buttons should reset what back does and where it goes, and all back gestures should end up on home eventually").

**Alternatives**
- **A tab resets Back (chosen):** the start screen, then the tab's page.
- Back walks through every page of the visit.

**Why:** a long visit plays in reverse otherwise. **Undo:** easy, code only.

**Replaces** [record 14 of Navigation and the recipe page top row](20261210-navigation.md#14-how-is-the-phones-back-on-the-start-screen-fixed) and [record 22](20261210-navigation.md#22-does-back-still-show-the-empty-new-recipe-page-after-a-photo-import) there, in part.

## 2. How does RSipe ask before it quits?

**Decision:** "Press Back again to quit" for 4 seconds, and a second Back in that time closes the app (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Back twice (chosen):** many Android apps do this.
- No question: Back on the start screen closes the app at once.
- A Quit button: Firefox ignores a page that closes itself, and Chrome does too after a move in the app.

**Why:** only the phone's own Back can close the app. **Undo:** easy, code only.

## 3. What happens in Firefox until 164, which fixes the gray window?

**Decision:** Back on the start screen stays there and says "Swipe up to leave. Firefox can't close the app with Back yet." (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **Stay and say so (chosen):** no gray window, except before the first tap after a start.
- Wait for Firefox 164 (planned 26 January 2027): no extra code, but the gray window comes at the second Back until then.

**Why:** a gray window looks like a broken app. **Undo:** easy; the code goes after Firefox 164.

## 4. Is "Ask before quitting" on or off at the start?

**Decision:** on, per device (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **On (chosen):** everyone gets the question, and who does not want it turns it off.
- Off: Back closes the app at once, and who wants the question turns it on.

**Why:** a Back too many then does not close the app. **Undo:** easy, one default.

## 5. Where does the back button go on a recipe opened from the week plan or the shopping list?

**Decision:** back to that page (Roel, 2026-12-25, from the autopilot question).

**Alternatives**
- **That page (chosen):** the button and the phone's Back agree, as from Find, At home, the offers and Statistics.
- Recipes: a short way to the start screen, with only the phone's Back going to the page.

**Why:** one rule for every page a recipe is opened from. **Undo:** easy, code only.
