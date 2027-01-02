# Who's eating

A member picks who they cook for: only themselves, one of their [groups](groups.md), or people from their groups. Every food rule check follows that pick, and the "Suggested" sort shows what fits everyone.

## What the member sees

- **The button** is an icon on the phone's start-screen title line, at the left end of its buttons (person, Filters, Search, New: [record 16 of Navigation](../decisions/20261210-navigation.md#16-in-which-order-are-the-start-screens-buttons)). On a wide screen it sits in Home's sidebar with its current value written out. It shows two people for a group or picked people, one person for only me. Without a pick the default group decides; with none, or while it is not loaded, one person. A badge counts the people eating, the member included, when more than one. Its accessible name and tooltip say who: "Home, 3 people, who's eating", "Only me, who's eating" or "3 people, who's eating" (picked people). For a group the badge counts its accepted members, and the name holds that number too. It is drawn right after the first screen, with an empty circle holding its place, so a start runs none of its code first ([Fast start](../fast-start.md)). Its texts are in `Strings`, which a start loads anyway. While the app is offline the button is off (`aria-disabled`), its name gives the reason, and an open sheet closes ([Connection state](connection.md)).
- **The sheet** ([Sheets](sheets.md)) has "Only me" and each group the member accepted, as radio buttons, then "Or pick people": a checkbox for each accepted member of those groups, once, without the member (`AccountStore.MemberId`, the id kept on the device, so the people show from the first render; with no id known yet it lists no one, and fills in when `/api/v1/me` answers, also while the sheet is open). A pick applies at once, so there is no Save. "Done", the cross, Escape, a tap beside it or the phone's Back button closes it (`PopupMenuBase`). Unticking the last person goes back to no pick. In no group, it says so and has a "Your groups" button that opens the Groups page (`GoButton`, not a link: [no text links](navigation.md#no-text-links)).
- **The checks:** the card mark, the "Fits my food rules" filter, the recipe page's block, the fitting variation and cooking mode all use the rules of the people picked ([Food rules of a group](group-food-rules.md)). The filter reads "Fits food rules: everyone eating" for a pick of people.
- **Dislikes** of the others are named: "Others don't like: mushrooms (Anna, Ben)" in the block, and the word "don't like" on the line. The member's own dislikes read as before. A dislike marks, breaks and hides nothing.
- **"Suggested"** is a sort order on the start screen and on the [Find page](find.md) ([below](#suggested)).
- **"Last cooked"** filters out what the people of the pick had ([More filters](more-filters.md#last-cooked)).

## How the pick reaches the checks

```mermaid
flowchart LR
    Button["Who's eating button"] --> Choice["EatingChoice: kept on the device"]
    Choice --> Calls["eating=me, g5 or u2,3"]
    Calls --> List["GET /api/v1/recipes"]
    Calls --> Rules["GET /api/v1/me/checked-food-rules"]
    Calls --> Cooked["GET /api/v1/recipes/{id}/cooked"]
    Calls --> AtHome["GET /api/v1/at-home/recipes"]
    AtHome --> Uses["Marks on the At home page"]
    List --> Cards["Marks, Fits and Last cooked filters, Suggested"]
    Rules --> Pages["Recipe page and cooking mode"]
    Cooked --> Sheet["Cooked sheet"]
```

- **Kept on the device,** in `localStorage` under `rsipe.eating`: the pick, and the name of a picked group, so the button reads right before any call. The server stores no pick. A sign-out forgets it.
- **No pick** means the default group, saved on the account (`/app/account/groups`). Saving another default clears the pick, so the checks follow the new default.
- **A change of pick** drops the rules in memory, the marks of the list and the search results (`EatingChoice.Set`), so nothing checked against the old pick stays on screen. An answer that was asked for the old pick is ignored.
- **The query value** `eating` is `me`, `g{group id}` or `u{user id},{user id}` (at most 50 people, never the member). Another shape is 400. A group the member did not accept, or a person who shares no accepted group with them, is 404, the same as an unknown id. Without the value, the server uses the default group.
- **A pick that is gone** (the member left the group, or a person left): the call answers 404, and the app fits the pick to the groups as they are now and calls once more (`EatingCalls`). With nothing left, there is no pick.

## Suggested

- It shows only the recipes that fit everyone eating: no avoided line, or a fit [with a variation or swaps](food-rules-details.md#the-lists-marks), and not above the lowest [spice limit](highest-spice-level.md), the same test as the "Fits" filter.
- What someone eating had in the last 4 weeks goes to the bottom ([Cooked meals](cooked-meals.md)). Above it they are ordered by the number of people eating, the member included, who don't like an ingredient of the recipe: fewest first, then the best rated (no rating counts as 3 stars, [Ratings](ratings.md)), then what nobody eating has had, or had longest ago, then newest (`RecipeSorter`). The dislike count looks at the lines of the recipe as written, not at swaps or variations.
- The last day eaten is one day for all the people eating together: the latest of their rows. Who counts follows this pick, the member included, and not food-rule sharing: a person who does not share their rules still counts as having eaten. A person whose "Remember what I ate" switch is off has no rows and counts for nothing.
- When nothing fits, it says "No recipe fits everyone who is eating."
- The Pinned row is not filtered.
- When the food rules can't be loaded, or the list is only the copy on the device, nothing is hidden and the newest come first. When the rules fail to load, the food rules notice shows with "Try again"; when the list or the search fails, a warning says that suggestions could not be worked out.

## Privacy

- Dislikes are shared like avoid rules: by name, with the people in a group both accepted, while the member has "Share my food rules with my groups" on ([Food rules](food-rules.md#what-the-member-sees)). That switch and the privacy line say so.
- A person who does not share, or has only been invited, shows by name under "Not checked", with no rule and no dislike.
- The cooked rows follow this pick too, but not the sharing switch: the list answers one last day eaten for all the people eating together, and no page shows who ate or when ([Cooked meals](cooked-meals.md)). A groupmate who reads the network traffic can see that day. With one other person picked, the ["Last cooked" filter](more-filters.md#last-cooked) can show on the page that this person had a recipe in the last 4 weeks or 12 months.
- No pick, rule, dislike or cooked day is logged.

## Files

- `src/RSipe.Lib/Groups/EatingPick.cs`, `src/RSipe.Lib/Food/DislikeCount.cs`, `src/RSipe.Lib/Recipes/RecipeSorter.cs`, `RecipeSortBy.cs`
- `src/RSipe.App/Food/GroupRuleSource.cs`, `RuleLookup.cs`, `FoodRulesEndpoints.cs`, `src/RSipe.App/Recipes/RecipeEndpoints.cs`, `RecipeOrchestrator.List.cs`, `RecipeOrchestrator.Fit.cs`, `CookedAudience.cs`, `CookedOrchestrator.cs`
- `src/RSipe.Client/Components/EatingButton.razor`, `src/RSipe.Client/Services/EatingChoice.cs`, `EatingCalls.cs`, `src/RSipe.Client/Pages/RecipeList.razor`, `FindPage.razor`, `RecipeSearchPage.cs`, `src/RSipe.Client/wwwroot/css/menus-and-settings.css`, `wide-layout.css`
- `tests/RSipe.Lib.Tests/Food/EatingTests.cs`, `tests/RSipe.App.Tests/EatingApiTests.cs`
