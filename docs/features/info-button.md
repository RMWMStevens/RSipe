# Short texts and the info button

No text on screen is longer than 80 characters in English or Dutch. A longer explanation sits behind an (i) button next to its short text, or in a closed accordion. The detail opens in the page under its text, not in a pop-up, so nothing covers the form. Roel's decisions: [Short texts and the info button](../decisions/20261225-short-texts-and-info-button.md).

## The rules

- **80 characters at most.** `UiTextTests.Texts_OnScreen_AreAtMostEightyCharacters_ExceptBehindAnInfoButton` reads every `.resx` of the client and fails a value over 80 characters, unless its key ends in `More` (the detail behind an (i)) or it is one of six kept keys: `NutritionSource`, `NutritionAdapted`, `TextInfoAi`, `PhotoInfoAi`, `PhotoInfoOneRecipe` and `CookingSwipeHint` (already behind an (i), or only for a screen reader). A later feature cannot bring a long text back.
- **One component.** `Components/InfoText.razor` shows the short text (a line, a label, a heading or a switch row) with the (i) and the detail under it. It keeps its own open state and starts closed. `AfterButton` puts a switch right of the (i), `AfterRow` content between the row and the detail.
- **The (i) is a real button** (`InfoButton.razor`): 44 by 44 px, a quiet grey icon without a filled circle, the accent ring and selected fill while open. It carries `aria-expanded`, `aria-controls` (the detail's id) and a name that says what the detail is about ("About the diet"). No two on a page share a name or an id, and the (i) is never inside a `<label>`.
- **A notice can hold an (i):** the detail opens inside the notice, under a line, in the notice's own colours. An alert reads out only its short text: `role="alert"` sits on the short text's own paragraph, never on the box that holds the (i) and its detail.
- **Not on paper.** `print.css` hides the (i) and its detail; the nutrition source keeps its own rule, as before.
- **Settings:** the (i) sits between the text and the switch, so all switches stay in one column.

## How to add an (i)

1. Put the short text in the resource file, in both languages, at most 80 characters.
2. Put the detail in the same file under the key `{Key}More`, and the button's name under `{Key}InfoLabel` ("About the diet" / "Over het dieet").
3. Wrap the short text in `InfoText`, with a unique `Id` on the page:

```razor
<InfoText Id="diet-info" InfoLabel="@Food["DietInfoLabel"]" More="@Food["DietHelpMore"]">
    <p>@Food["DietHelp"]</p>
</InfoText>
```

- The detail gets `id="@Id"` and the button points to it with `aria-controls`, so the two stay connected.
- For a switch or a fieldset, put the (i) in the row next to the label, not inside the `<label>` or `<legend>`; name the group with `aria-labelledby` instead.
- In a notice that is an alert, keep `role="alert"` on the short text's `<p>` only.
4. Run `UiTextTests` and `InfoTextMarkupTests`; they read the markup and fail when a usage misses its id, name or detail, when two on one file share an id, or when an alert wraps an (i).

## Files

- `src/RSipe.Client/Components/InfoText.razor`, `InfoButton.razor`
- `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (`.info-row`, `.info-panel`, `.info-button`), `menus-and-settings.css`, `page-top-and-buttons.css`, `app.css`, `account-shopping-and-groups.css`, `print.css`
- `tests/RSipe.App.Tests/InfoTextMarkupTests.cs`, `UiTextTests.cs`
