# Short messages

What says that something worked shows for a few seconds in one place at the bottom of the window, so it does not push the page. It is a dark bar on a light page and a light bar on a dark page ([record 1](../decisions/20261222-short-messages.md#1-how-does-a-short-message-look)).

```mermaid
flowchart LR
    page["A page: Messages.Show"] --> store["ShortMessages<br/>one message"]
    store --> bar["ShortMessageBar<br/>above the timers bar and the bottom bar"]
    bar -->|"8 s with a button, 4 s without"| gone["gone"]
    bar -->|"button"| action["Open or Undo, then gone"]
```

## The rules

- **One at a time.** A new message takes the old one's place, with its own time.
- **It goes by itself** after 8 seconds with a button and 4 without. It stays while the button has the focus or the pointer is on it.
- **It stays across pages,** so an Undo still works after a tap on another page. It goes when a session ends, and when another member signs in (`AccountStore`, [accounts](accounts.md)).
- **It is not printed.** It lies over the content, above the timers bar and the bottom bar, and at the bottom of the window where neither shows, also on a short page. In [cooking mode](cooking-mode.md) it takes its own room, so it covers no button.
- **A screen reader hears it once:** the `role="status"` region is always in the page, and each message is a new element in it. The button is described by the text.
- **Focus.** A focused element scrolls clear of the message. When the button goes, the focus goes to the element the message names (`ShortMessage.FocusNext`), else the page title.

## What shows there

| Where | Message | Button |
|---|---|---|
| Recipe page: "Add to shopping list" | On your shopping list, changed, or already on it | Open |
| Recipe page: "Add to week plan" | What was added | Open |
| Recipe page "Add to week plan", the [At home](at-home.md) calendar button | "Your plans could not be loaded. Try again." | |
| [At home](at-home.md): the calendar button on a recipe | What was added; that the recipe is not available or could not be read | Open, after an add |
| Recipe page: "Add to my recipes" | Added or removed | |
| Recipe page: the [rating](ratings.md) sheet | "Your rating is saved." or "Your rating is removed." | Undo after a removal |
| Recipe page, cooking mode and week page: "Cooked" | "Marked as cooked for 1 person." or "for {n} people." | Undo, when the save added rows or took something off At home |
| Week page: add to the shopping list | How many recipes, and the days | Open |
| Week page: "+" on a day | What was added | |
| Week page: "Remove meal" | "{name} removed." | Undo (not when the recipe is not available) |
| Week page: a [ready item or note](day-entries.md) | What was added; "{name} marked as eaten."; "{name} removed." | Undo (not after adding a ready item) |
| Shopping list: remove a recipe | "{name} removed." | Undo |
| [At home](at-home.md): remove an item | "{name} removed." | Undo |
| Shopping list: "Copy" | "List copied." | |
| [Recipe history](recipe-history.md): "Restore" (shows on the recipe page) | Which version is back | |
| Group, Groups and People pages | Added, removed, invited, accepted, declined, default group, request deleted | |
| Back on the start screen of the installed app on Android ([Back and quitting](back-and-quitting.md#quitting-the-installed-app)) | "Press Back again to quit", or "Swipe up to leave. Firefox can't close the app with Back yet." | |

**Stays in the page:** an error, a full shopping list, "Not added: …", "Nothing is planned for …", and any other text the member must act on (the calendar button's two failures above are short messages). Texts that only a screen reader gets ("Name saved.", a person removed) stay where they were.

## Undo

**Week plan.** `WeekApi.RestoreAsync` adds the removed meal again with the same call as a new meal, so it gets a new id. A 409 "already planned" counts as done: a meal is there. When the call fails, the message says "{name} could not be put back." with "Try again". `WeekApi.Restored` makes an open week page read its days again.

**Ready items and notes.** Undo deletes a new note, takes back "Eaten" or puts back a removed entry (`DayEntryApi`; [the calls](day-entries.md#the-api)). `DayEntryApi.Undone` makes an open week page read the entries and the At home card again. When the call fails, the message says "{name} could not be put back.", or "That did not save." for a new note, with "Try again". A note that is gone already counts as deleted.

**Shopping list.** `ShoppingList.Remove` returns what it took: the pick, its place and, after the last recipe, the moved staples. `Restore` puts them back. It does nothing when the recipe was added again meanwhile, and nothing when the list holds 20 recipes by then ([record 2](../decisions/20261222-short-messages.md#2-does-a-message-offer-undo-after-a-removal)). `ShoppingStore.Restored` makes an open list page show the recipe.

**At home.** `AtHomeApi.RestoreAsync` adds the item back with what was taken: a cross on "3 × 250 g" puts 3 packs back, and a − on the last pack puts 1 back. One add holds at most 99 packs; a row that held more comes back with 99 and the message "At most 99 packs.". `AtHomeApi.Restored` makes an open At home, week or shopping page read the list again, also after a Cooked save or its Undo that took something off. When the call fails, the message says "That did not save."

**Ratings.** Undo saves the removed stars again ([Ratings](ratings.md#what-the-user-sees)). When the call fails, the message says "Your rating was not put back." with "Try again".

**Cooked.** Undo removes exactly the rows the save added and puts back the packs it took off At home (`DELETE /api/v1/recipes/{id}/cooked?rows=...&taken=...`); rows already gone change nothing, and only rows of the recipe that belong to the caller or an accepted groupmate go ([Cooked meals](cooked-meals.md#used-from-at-home)). `CookedApi.Undone` makes an open week page read its days again. When not all of At home can be put back, the message says "The mark is undone, but not all of At home was put back. Check it there." When the call fails, it says "Undoing did not work." with "Try again".

## Files

- `src/RSipe.Client/Components/RecipeRatingSection.razor`, `src/RSipe.Client/Components/CookedButton.razor`
- `src/RSipe.Client/Services/ShortMessages.cs`, `src/RSipe.Client/Layout/ShortMessageBar.razor`, `src/RSipe.Client/Layout/MainLayout.razor`
- `src/RSipe.Client/Services/AccountStore.cs` (clears it), `tests/RSipe.App.Tests/SessionEndTests.cs`
- `src/RSipe.Client/wwwroot/css/navigation.css` (place and colours), `motion.css` (it rises in), `print.css`
- `src/RSipe.Lib/Shopping/ShoppingList.cs`, `ShoppingRemoved.cs`, `src/RSipe.Client/Services/ShoppingStore.cs`
- `src/RSipe.Client/Pages/WeekPage.razor`, `src/RSipe.Client/Services/WeekApi.cs`, `CookedApi.cs`, `DayEntryApi.cs`
- `src/RSipe.Client/Pages/AtHomePage.razor`, `ShoppingPage.razor`, `src/RSipe.Client/Services/AtHomeApi.cs`
- Tests: `tests/RSipe.App.Tests/ShortMessagesTests.cs`, `ShoppingStoreTests.cs`, `AtHomeApiClientTests.cs`, `tests/RSipe.Lib.Tests/Shopping/ShoppingListTests.cs`
