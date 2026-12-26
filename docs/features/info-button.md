# Short texts and the info button

No text on screen is longer than 80 characters in English or Dutch. A longer explanation sits behind an (i) button next to its short text, or in a closed accordion. The detail opens in the page under its text, not in a pop-up, so nothing covers the form. Roel's decisions: [Short texts and the info button](../decisions/20261225-short-texts-and-info-button.md).

## The rules

- **80 characters at most.** `UiTextTests.Texts_OnScreen_AreAtMostEightyCharacters_ExceptBehindAnInfoButton` reads every `.resx` of the client and fails a value over 80 characters, unless its key ends in `More` (the detail behind an (i)) or it is one of six kept keys: `NutritionSource`, `NutritionAdapted`, `TextInfoAi`, `PhotoInfoAi`, `PhotoInfoOneRecipe` and `CookingSwipeHint` (already behind an (i), or only for a screen reader). A later feature cannot bring a long text back.
- **One component.** `Components/InfoText.razor` shows the short text (a line, a label, a heading or a switch row) with the (i) and the detail under it. It keeps its own open state and starts closed. `AfterButton` puts a switch right of the (i), `AfterRow` content between the row and the detail.
- **The (i) is a real button** (`InfoButton.razor`): 44 by 44 px, a quiet grey icon without a filled circle, the accent ring and selected fill while open. It carries `aria-expanded`, `aria-controls` (the detail's id) and a name that says what the detail is about ("About the diet"). No two on a page share a name or an id, and the (i) is never inside a `<label>`.
- **A notice can hold an (i):** the detail opens inside the notice, under a line, in the notice's own colours. A warning notice with an (i) is `WarningNotice.razor`. A live region reads out only the short text: the role sits on the short text's own paragraph, never on the box that holds the (i) and its detail.
- **Not on paper.** `print.css` hides the (i) and its detail; the nutrition source keeps its own rule, as before.
- **Settings:** the (i) sits between the text and the switch, so all switches stay in one column.

## How to add an (i)

1. Put the short text in the resource file, in both languages, at most 80 characters.
2. Put the detail in the same file under the key `{Key}More`, and the button's name under `{Key}InfoLabel` ("About this estimate" / "Over deze schatting").
3. Wrap the short text in `InfoText`, with a unique `Id` on the page (the Statistics page's estimate, `StatisticsPage.razor`):

```razor
<InfoText Id="estimate-info" InfoLabel="@Text["EstimateInfoLabel"]" More="@Text["EstimateMore"]">
    <p class="note">@Text["Estimate"]</p>
</InfoText>
```

4. Run `UiTextTests` and `InfoTextMarkupTests`. They read every usage in the client's `.razor` files and fail when a usage misses its id, name or detail, when two on one file share an id, when two different details share a name, or when an (i) sits inside an open `<label>`. The live-role test reads `WarningNotice.razor` and the five files that show a notice with an (i): `ReminderSettings.razor`, `InviteSettings.razor`, `BarcodeScanner.razor`, `SwapsPage.razor` and `ContributedVariationPage.razor`.

- The detail gets `id="@Id"` and the button points to it with `aria-controls`, so the two stay connected.
- For a switch or a fieldset, put the (i) in the row next to the label, not inside the `<label>` or `<legend>`; name the group with `aria-labelledby` instead.
- A warning notice with an (i) uses `WarningNotice` (`Components/WarningNotice.razor`): it takes the short text (`Message`, with its id in `MessageId`), the detail and the button's name, and puts the live role on the short text's own paragraph, with the (i) and the detail outside it. `AnnouncedElsewhere` aria-hides that paragraph when another region in the page announces the same text (the contributed variation's notice), so a screen reader reads the sentence once; set it only when nothing points `aria-describedby` at `MessageId`. In a notice that is an alert, `role="alert"` sits on the short text's `<p>` only. `AfterDetail` puts extra content inside the box under the detail, for a list the notice owns (the contributed variation's problems, `ContributedVariationPage.razor`).

## Files

- `src/RSipe.Client/Components/InfoText.razor`, `InfoButton.razor`, `WarningNotice.razor`
- `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (`.info-row`, `.info-panel`, `.info-button`), `menus-and-settings.css`, `page-top-and-buttons.css`, `app.css`, `account-shopping-and-groups.css`, `print.css`
- `tests/RSipe.App.Tests/InfoTextMarkupTests.cs`, `UiTextTests.cs`
