# Food rules of a group

A member's checks (the card mark, the "Fits" filter, the recipe page, the fitting variation and cooking mode) use their own [food rules](food-rules.md) plus the rules of the others eating. Who that is comes from the [Who's eating](whos-eating.md) pick. Without a pick it is one [group](groups.md), the member's **default group**, or nobody: then only the member's own rules count.

```mermaid
flowchart LR
    Mine["My own rules"] --> Merge
    Extra["The group's extra rules"] --> Part["Group part"]
    Others["Diet, spice limit, allergens and avoided ingredients of every other person eating who shares"] --> Part
    Part --> Merge["Checked rules: strictest diet, lowest spice limit, all allergens, all avoided ingredients"]
    Merge --> Checks["Mark, Fits filter, warnings, fitting variation, cooking mode"]
```

## What counts

- **The group part** is the group's extra rules and the diet, [spice limit](highest-spice-level.md), avoided allergens and avoided ingredients of the other members of the group who accepted it and share their rules (`GroupRuleSource`). A pick of people has no extra rules: it is the rules of each picked person who shares. The member's own rules are not in the part, so it does not change when the member saves their own rules. The strictest diet wins (`FoodRuleMerge.Strictest`: Vegan before Vegetarian), the lowest [spice limit](highest-spice-level.md#who-counts) wins (`FoodRuleMerge.Lowest`), allergens add up, and an ingredient avoided in two places is one rule.
- **Who counts:** a person counts only when they accepted the group ([Invitations](groups.md#invitations)) and have the switch "Share my food rules with my groups" on ([Food rules](food-rules.md#what-the-member-sees)). An invited person's rules, and the rules of a person who does not share, are in no field of any call and in no check. They show as a gap, by name (below).
- **Dislikes** of the same people are named, and count in the "Suggested" order ([Who's eating](whos-eating.md#suggested)). A dislike marks and hides nothing. A group's extra rules have no dislikes.

## The answer and the warnings

- **Names:** `GET /api/v1/me/checked-food-rules` gives `{mine, group}` where `group` is `{groupId, groupName, diet, avoidAllergens, avoidIngredients, extra, people, notSharing, invited, spiceMax}`. The first five fields and `spiceMax` are the merge, kept for a client that does not know the others. `extra` is the group's own rules. `people` is one entry per accepted, sharing person: `{userId, name, diet, avoidAllergens, avoidIngredients, dislikeIngredients, spiceMax}`. `notSharing` and `invited` are names only, with no rule. For a pick of people, `groupId` is 0 and `groupName` is empty. The members of a group see each other's rules with their names, because everyone accepted ([decisions](../decisions/20261214-groups.md)). An ingredient the caller may not see (only someone's draft uses it) is left out of it, as no recipe the caller can open has it. A member who left the app has no rules and no membership, so they drop out.
- **Warnings** name the person: "Leave out: pork and beef mince (Ben's diet), butter (milk: Anna), cumin (rule of group Home)" (`FoodRuleCheck.Of`, `LineCheck.Others`). Several people with the same allergen share one reason ("milk: Anna, Ben"). When the member's own rules avoid the line too, it reads as it does without a group ("bread (gluten)"). A line that only others avoid has the word "avoid" and the strike-through like any other. Dislikes of others read "Others don't like: mushrooms (Anna)". Below the lines, one "Not checked" line per person: "Not checked: Ben has not accepted the invitation yet", "Not checked: Cleo does not share their food rules" (`FoodRuleReport.Invited`, `NotSharing`). A recipe with no avoided line still shows them, and the block is open then. With a group the "Fits" switch reads "Fits food rules: me and {group}" and shows also for a member with no rule of their own.

## Where it applies

- **The list** is checked on the server with the same merge (`RuleLookup` reads `GroupRuleSource`), so the card mark and the filter agree with the recipe page. Only accepted, sharing people mark a recipe. A list call adds 1 small query without a group, 3 more with a group, and 2 with a pick of people. The dislikes are counted from the list query itself. Measured on 16 Dec 2026 on a Release build on a PC with 10 recipes and a default group, 3 runs of 200 calls: median 16.9 ms, the same as without this feature (16.8 to 16.9 ms).
- **The group page** lists each other accepted, sharing member with their rules and dislikes, and the same two "Not checked" kinds (`GET /api/v1/groups/{id}/people-food-rules`, the same part as above, 404 for anyone who has not accepted). It is read when the page opens and again after each add or remove. When the first read fails, the section says so and has "Try again", read out with the section's title.
- **Extra rules:** `GET` and `PUT /api/v1/groups/{id}/food-rules` give and take the group's diet, spice limit, allergens and avoided ingredients, with no dislikes (`GroupFoodRulesOrchestrator`). Only members read or save them (404 for anyone else), any member may save, and a save follows the same limits as a member's own rules (`FoodRulesRules.Check`: 50 ingredients, a known diet and allergens, a [spice limit](highest-spice-level.md#data) of none, Not spicy, Mild or Medium, no repeated ingredient). A save replaces what the member can see: a rule on an ingredient that only another member's draft uses stays, and counts toward the 50.
- **The default group:** `GET` and `PUT /api/v1/groups/default` read and save `{groupId}` (`null` is "only my rules"; 404 for a group the caller is not in). Making a group sets it as the creator's default when they have none, and so does accepting an invite. Being invited never changes a member's default. Leaving or being removed, deleting the group, and leaving the app set it back to "only my rules". The default belongs to the account, so it is the same on every device.

## On the device

`FoodRulesStore` holds both parts in memory only and forgets them at sign-out, like the member's own rules. They are read at the first page that needs them. A change on a group page marks them old (`Invalidate`), so the next page reads them again. A new pick, or a default group the member saves, forgets them. A groupmate's change to their own rules shows at the member's next start. The note under the sharing switch on the food rules page stays in sight ("Your groups then see your rules, with your name."); an (i) beside it opens who sees the rules: nobody before the member accepts a group, and in a group they accepted the others, with the member's name, while the switch is on, and what Off does.

**Never logged:** a rule, an allergen, a diet, a pick or a group name is in no log, span or metric. A refused group call logs the group id and the name of the broken rule.

## Tests

`GroupFoodRulesTests` (extra rules, the default in each case, the group part, the list mark and filter), `GroupFoodRulesMigrationTests`, `FoodRulesPrivacyTests` (nothing logged), `FoodRulesStoreTests`, `EatingApiTests` and, in the Lib tests, `GroupFoodRulesTests` (merge, source of a line, fitting variation).

## Files

- `src/RSipe.App/Food/GroupRuleSource.cs`, `RuleLookup.cs`, `FoodRulesOrchestrator.cs`, `FoodRulesEndpoints.cs`, `src/RSipe.App/Groups/GroupFoodRulesOrchestrator.cs`
- `src/RSipe.Lib/Food/` (`CheckedFoodRules`, `GroupFoodRulePart`, `GroupPersonRules`, `OtherReason`, `GroupFoodRulesSave`, `FoodRuleMerge`, `FoodRuleReport`, `FoodRuleCheck`, `LineCheck`, `SpiceWarning`)
- `src/RSipe.Client/Components/GroupPeopleRules.razor`, `NotCheckedItems.razor`, `FoodRuleFields.razor`, `FoodRuleBlock.razor`, `FoodText.cs`, `RecipeFilterPanel.razor`, `Services/AccountApi.cs`, `FoodRulesStore.cs`
