# Prep ahead

The steps of a recipe page have two tabs, "All steps" and "Prep ahead" (Dutch "Alle stappen" and "Vooraf"). "Prep ahead" lists only the side work (chopping, marinating, preheating), so the cook can do it before the cooking starts. It works on any recipe. The tabs show only when at least one step counts as side work.

The view reads the recipe the page already has, so it makes no server call, follows the servings stepper and the picked variation, and works from an offline copy. Nothing is stored: every recipe opens on "All steps". The cooking mode and the print layout do not change.

## What the cook sees

```mermaid
block-beta
    columns 4
    tabs["(All steps) [Prep ahead]"]:4
    note["RSipe picked these by the words in the steps."]:4
    step2["② Preheat the oven to 200 °C."]:4
    step3["③ Snijd de wortel (150 g) in ringen."]:4
```

- The tabs sit above the steps, under the "amounts in brackets" note of a scaled recipe. They are chips with the same look and keyboard keys as the tabs of the [import page](import.md): one tab stop, the arrow keys, Home and End. The open tab has an accent edge and bold text, so colour is not the only sign.
- "Prep ahead" shows each step with the number it has under "All steps", so "step 3" means the same step in both. Amounts in brackets, food-rule strikes, variation marks and timers are the same as in "All steps": both lists are the `StepList` component with the page's amounts. A timer started in one tab is the same timer in the other.
- A line "RSipe picked these by the words in the steps." (Dutch "RSipe koos deze op woorden in de stappen.") shows under the tabs when the words picked the steps, not the author.
- Print always prints the full recipe, whichever tab is open. The tabs and the line are not printed.

## Which steps count

```mermaid
flowchart TD
    start["The steps on screen<br/>(the picked variation)"] --> prepList{"Prep-first recipe with<br/>at least one prep step?"}
    prepList -- yes --> author["Exactly the author's Prep list"]
    prepList -- no --> words["The steps PrepWords picks"]
    words --> any{"Any step?"}
    author --> tabs["Show the tabs"]
    any -- yes --> tabs
    any -- no --> none["No tabs: the page is as before"]
```

- `PrepAhead.Of(CookingSteps)` returns the step numbers and whether the words picked them (`ByWords`). A prep-first recipe with a Prep list shows exactly that list, as the author made it. `IsPrep` on a one-list recipe is ignored: the editor keeps it when the author switches layout, and `CookingSteps.Of` already ignores it.
- An imported recipe, a one-list recipe and a prep-first recipe with no prep step get the steps that `PrepWords.IsPrepAhead` picks.
- A variation can add or replace a step, so the picks are made again when a variation is picked.

### The word list

`PrepWords` holds a Dutch and an English list and uses both on every step: a step can be in either language, and a translation is shown in the reader's. Case and accents don't count, and only whole words match ("hak" is not in "hakbijl"). The lists have the imperative, the infinitive and the stem of each verb, not the participle: "add the chopped onion" is cooking.

| Group | Dutch | English |
|---|---|---|
| Cut | snijd, snijden, snij, snipper, snipperen, hak, hakken | chop, dice, slice |
| Marinate, soak | marineer, marineren, weken, inweken | marinate, soak |
| Peel, grate, weigh | schil, schillen, pel, pellen, raspen, afwegen, weeg | peel, grate, weigh |
| Thaw, rinse, wash | ontdooi, ontdooien, spoel, spoelen, wassen | thaw, defrost, rinse, wash |
| Preheat | voorverwarmen, voorverwarm, "verwarm … voor" with an oven, "verwarm de oven" | preheat, pre-heat, "heat the oven" |

- A step with a cooking word is left out ("Chop the onion and fry it" is not picked), because it can't be done ahead. The cooking words are bak, kook, fruit, stoof, rooster, braad, frituur, grill, stoom, fry, boil, simmer, roast, bake, saute, braise, sear, steam, verhit and cook, with their usual forms. A word with a hyphen counts by its parts ("stir-fry" has "fry"). Serving is not side work either: "serveer", "serveren" and "serve" also leave a step out.
- A preheat step counts whatever else it says ("Preheat the oven and bake" counts). "Verwarm … voor" counts only with "oven", "grill", "airfryer" or "heteluchtoven" in the step, because "voor" is also "for" and "before": "Verwarm de soep voor het serveren" does not count.
- Words that are also another word are left out: "was" (Dutch "wash" and "was"), "week", "cut", "rasp". Two known misses: "weken" is also the plural of "week", and the English noun "fruit" is the Dutch cooking word, so "wash the fruit" stays under "All steps". The picks are a help, not a guarantee: the line under the tabs says so.

## How it is built

- `RecipePage.razor` makes the picks each time the lines and steps are worked out (`ApplyVariation`, in `RecipePage.Variations.cs`) and keeps `_showPrep` (in `RecipePage.State.cs`). It resets when another recipe opens, and keeps the tab when the same recipe arrives again (the server's copy after an offline one).
- `Tabs.razor` draws the tabs and their keys (the [import page](import.md) uses it too). The page gives it the two tabs, the classes `prep-tabs no-print` and the ids prefix `prep-`. The page draws the panels: `#prep-panel-all` (the steps as before) and `#prep-panel-prep` (the picked steps).
- With "Prep ahead" open, `#prep-panel-all` stays in the page with the class `steps-panel-off`, which hides it on screen only (`@media screen` in `css/editor-fields-and-notices.css`). So the page still prints whole. The picked steps are drawn only while their tab is open. The steps have the ids `step-{n}`, and while "Prep ahead" is open the full steps take `all-step-{n}`, so no id is in the page twice and a link to `#step-{n}` (a row of the timers bar) goes to the step that shows. A page opened at a step address opens on "All steps", and so does a variation picked from a timers bar row (the step is looked up on "All steps"). A tap on a row for the recipe and variation that are open only changes the address's `#step-{n}`, and Blazor scrolls to that element without telling the page: with "Prep ahead" open, such a tap scrolls to a step that is in the prep list, and does nothing for a cooking step. That is a known limit. The two panels have the class `steps-panel`, which spaces their headings and lists as `.recipe-section` does.
- `StepList.razor` takes the optional `Numbers` (the number of each step, shown as the step's number and its `value`) and `IdPrefix`.

## Checks

- `tests/RSipe.Lib.Tests/Cooking/PrepWordsTests.cs` and `PrepAheadTests.cs`: each group in both languages, the cooking exception, the preheat exception, whole words, case and accents; a Prep list, an imported recipe, stale `IsPrep` and a variation that adds a step.
- The browser check (outside this repo, with the feature's notes) runs a local build in Edge at 320, 390 and 1280 px: the tabs, the numbers, the amounts, a timer across the tabs, servings, a variation, no request on a switch (also offline), print, the keys, contrast and axe.

## Files

- `src/RSipe.Lib/Cooking/PrepWords.cs`, `src/RSipe.Lib/Cooking/PrepAhead.cs`
- `src/RSipe.Client/Pages/RecipePage.razor`, `src/RSipe.Client/Pages/RecipePage.Variations.cs`, `src/RSipe.Client/Pages/RecipePage.State.cs`, `src/RSipe.Client/Components/Tabs.razor`, `src/RSipe.Client/Components/StepList.razor`
- `src/RSipe.Lib/Recipes/IngredientMentions.cs` (`Words`, the word splitter `PrepWords` shares)
- `src/RSipe.Client/wwwroot/css/editor-fields-and-notices.css` (`.prep-tabs`, `.steps-panel`, `.steps-panel-off`), `src/RSipe.Client/wwwroot/css/print.css` (`.steps-panel`)
- `src/RSipe.Client/Resources/Strings.resx`, `src/RSipe.Client/Resources/Strings.nl.resx` (`StepsViewTabs`, `AllSteps`, `PrepAhead`, `PrepAheadByWords`)
- `tests/RSipe.Lib.Tests/Cooking/PrepWordsTests.cs`, `tests/RSipe.Lib.Tests/Cooking/PrepAheadTests.cs`
