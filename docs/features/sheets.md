# Sheets

A form, the filters, the sort orders and who's eating open in one sheet over the page: at the bottom of a phone, a card in the middle from 600 px. The page stays where it is ([records](../decisions/20261222-sheets.md)).

```mermaid
flowchart TB
    page["A page sets its flag"] --> sheet["Sheet.razor in the markup"]
    sheet --> open["rsipe.dialog.sheet: showModal"]
    open --> closes["Close, Escape, the phone's Back,<br/>or a tap beside (not for a form)"]
    closes --> gone["the dialog's close event, OnClose,<br/>the page takes it out"]
```

```mermaid
block-beta
    columns 1
    head["Title (and a cross when there is nothing to save)"]
    body["Body: scrolls"]
    foot["Close · Save"]
```

## The rules

- **One component,** `Components/Sheet.razor`, on a native `<dialog>`. It exists only while open. Its optional `TitleContent` replaces the plain `Title` inside the same `h2` when the title needs markup. The title and the buttons stay, the body scrolls, also with Larger text.
- **It slides up** on a phone and grows from its middle from 600 px; with reduce motion it fades. It closes at once ([motion](motion.md)).
- **It closes** with its button (Close, or the cross), Escape, the phone's Back, and stays on the page. A sheet with nothing to type also closes with a tap beside it; a form does not, so typed text is not lost.
- **Focus** goes with a mouse to the field marked `data-sheet-focus`, else to the sheet, so no keyboard opens by itself. A button marked `autofocus` keeps it: "Keep it" in Delete recipe, "Close" in Keep the other. Changing a line or a swap, adding or changing an admin ingredient, and the Cooked sheet mark no field. It goes back to the button that opened the sheet, or to the page title when that button is gone.
- **On-screen keyboard.** The sheet stands above it, so the typed field and the buttons both show. A field with suggestions goes to the top of the body, its list under it. The bottom bar hides while a field has the focus. There is no `interactive-widget` in the viewport tag: it would flip the [wide layout](wide-layout.md) while typing on a tablet.
- **Offline.** What holds for a form holds in a sheet: the offline reason at Save, the messages at a refused field, no pull-to-refresh or update while it is open ([app updates](app-updates.md)). When a part goes offline, its sheet closes and opens again with what was typed once the connection is back.
- **A save** closes the sheet or shows its message, as the form did before.

## What opens in a sheet

| Where | Sheet |
|---|---|
| Start and Find | Filters, Sort, Who's eating. A filter applies at once; "Show n recipes" and "Clear all" stay in view |
| Recipe page | Share, Delete recipe (admin), Copy variations, Keep the other, Add to week plan, Ratings, Cooked |
| Week page | Plan and shopping days, "+" on a day (pick a recipe or a [ready item](day-entries.md)), Add or edit a meal, ready item or note, "Which days?", Cooked |
| [At home](at-home.md) | Add to the list (search, picks with their count), edit an item's pack and tick |
| Cooking mode | Cooked, at "All steps" |
| Editor | Add or change an ingredient, new and renamed section, variation changes, Delete recipe, Keep the other |
| Contributed variation | Variation changes |
| Swaps, Groups | Edit a swap, New group |
| [Admin ingredients](admin-ingredients.md) | Add and edit. From 840x480 the form stays beside the list |

The other remove questions stay in the page, or in the form's sheet (a line that variations change). "Remove meal" asks nothing: it has [Undo](short-messages.md#undo).

## Files

- `src/RSipe.Client/Components/Sheet.razor`, `src/RSipe.Client/Services/BrowserDialog.cs`
- `src/RSipe.Client/wwwroot/js/app.js` (open, keyboard, offline gate)
- `src/RSipe.Client/wwwroot/css/share-dialog-and-recipe-list.css` (`.sheet`), `motion.css`, `wide-layout.css`
- `src/RSipe.Client/Components/WeekMealForm.razor`, `WeekAddSheet.razor`, `DayEntryForm.razor`, `IngredientForm.razor`, `IngredientAdminRow.razor`, `VariationsEditor.razor`
- Tests: `tests/js/app-sheet.test.mjs`, `app-offline-gate.test.mjs`, `tests/RSipe.App.Tests/SheetMarkupTests.cs`, `RecipeDeleteMarkupTests.cs`
