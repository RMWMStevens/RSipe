# Save button

After a successful save, a Save button shows the result itself: a check mark and "Saved" ("Opgeslagen" in Dutch) on a green fill, for 2 seconds, then its own text again. There is no "saved" line next to or under it. One component, `SaveButton`, does this on four buttons of three pages, so the look and the timing are the same everywhere ([records 20 to 22 of Groups](../decisions/20261214-groups.md#20-how-does-a-save-button-show-that-it-saved)).

## Where it is used

| Page | Button | Its own text | Sentence for screen readers |
|---|---|---|---|
| [Group page](groups.md) | Rename (outline) | Save | "Name saved." |
| [Group page](groups.md) | Extra food rules (primary, wide) | Save | "Extra food rules saved." |
| [Food rules](food-rules.md) | Your rules (primary, wide) | Save | "Your food rules are saved." |
| [Barcode scan](barcode-scan.md) | Product page, cooking time (primary) | Save time | "Saved." |

The other Save buttons (the editor, the week meal form, the contributed variation page, the swap edit form, the add and edit forms of the admin Ingredients page) close the form or leave the page after a save, so they show no result. The "Copied" lines of Copy are not Save and stay text.

## How it works

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Showing: Saved turns true
    Showing --> Idle: 2 seconds pass
    Showing --> Idle: Saved turns false (an edit, or a new save)
```

- The page owns the state. Each page passes `Saved` from its own state: the field that holds the sentence on the group page (`_nameSaved`, `_extraSaved`) and the food rules page (`_saved`), `_timeSaved` on the product page. The page clears it when the member edits anything and at the start of a save. A button that appears with `Saved` already true shows nothing.
- `SaveButton` starts a 2-second timer (`Task.Delay`) when `Saved` turns true, and cancels it when `Saved` turns false or the page goes (`Dispose`). `Saved` stays true after the 2 seconds, so a second save is a change from false to true again and shows "Saved" again.
- While it shows "Saved", the button has the class `button-saved` (`css/page-top-and-buttons.css`): `--on-success` text on a `--success` fill and edge, also under the mouse. It keeps its size rules (44 px high, 48 px for `button-wide`). The change is instant: the motion rules allow only `transform` and `opacity` to animate ([Motion](motion.md)). The button stays enabled; a second press saves again.
- The check mark is an inline SVG with `aria-hidden`; the word carries the meaning, so colour is never the only signal.

## Screen readers (WCAG 4.1.3)

Each page keeps a status region (`role="status"`) in the page from the start, because a screen reader may not announce a region that arrives with its text. After a save it holds the sentence in the table above, hidden from sight with `.visually-hidden`. The sentence stays until the next edit. A failed save is not hidden: the page shows its text line (`notice-warning` or the page's error line), and the button stays at its own text.

## Colours

`--success` and `--on-success` are in both palettes of `css/app.css` and in the print palette. They are not `--code-green`: that colour means "vegan" on variation icons. Contrast, dark / light: `--on-success` on `--success` 10.05 / 6.38, `--success` on `--bg` 10.05 / 5.89, on `--panel` 8.73 / 6.38 (computed 18 Dec 2026). `ThemeTests` guards at least 4.5 for the text and 3 for the fill on `--bg` and `--panel`. See [Theme](theme.md#the-palettes).

## Files

- `src/RSipe.Client/Components/SaveButton.razor`
- `src/RSipe.Client/Pages/GroupPage.razor`, `src/RSipe.Client/Pages/FoodRulesPage.razor`, `src/RSipe.Client/Scanning/ProductPage.razor`
- `src/RSipe.Client/wwwroot/css/page-top-and-buttons.css`, `src/RSipe.Client/wwwroot/css/app.css`, `src/RSipe.Client/wwwroot/css/print.css`
- `src/RSipe.Client/Resources/Strings.resx` and `Strings.nl.resx` (`Saved`)
- `tests/RSipe.App.Tests/ThemeTests.cs`, `tests/RSipe.App.Tests/SaveButtonTests.cs` (the markup, read as text: the client has no component tests)
