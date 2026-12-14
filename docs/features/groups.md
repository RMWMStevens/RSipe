# Groups

A member can make a group, such as "Home", and add the people they cook with. The recipes of the people in a group show on the start screen, and [Find](find.md) lists everyone else. A group never hides a recipe: every member still sees every published recipe, and anyone can open one by its link or from Find. Groups only change which list a recipe is on. A group can also hold food rules for the people it cooks for, and a member can check recipes against one group's rules next to their own ([Food rules of a group](#food-rules-of-a-group)).

## The lists

```mermaid
flowchart TD
    Recipe["A recipe"] --> Mine{"Mine, or I pinned it?"}
    Mine -->|yes| Home["Start screen"]
    Mine -->|no| Pub{"Published?"}
    Pub -->|no| Hidden["Seen by its author only"]
    Pub -->|yes| Share{"Its author shares a group with me?"}
    Share -->|yes| Home
    Share -->|no| Find["Find page"]
```

The server decides: `RecipeOrchestrator.Filter` builds "the members who share a group with the caller" (`Groupmates`) from `GroupMembers`, and `by=home` and `by=others` use it ([API](search.md#api)). A member in two shared groups counts once. A search or filter on either page works inside its set. The cook filter of Find (`GET /api/v1/recipes/cooks`) leaves out the same members, so it offers only people whose recipes are on Find. The start screen keeps its list on the device as before ([Recipes](recipes.md#the-start-screen-and-fast-start)): the next fresh list replaces it, so a change in a group shows when the start screen opens. The device also keeps a full copy of each of these recipes ([Offline recipes](offline-recipes.md)).

## The pages

- **Account page:** a "Groups" card opens `/account/groups`.
- **`/account/groups`** (`GroupsPage`): the intro, "New group" (a name field, 1 to 60 characters after trimming, then "Create", which opens the new group), and the member's groups by name, each a link card with its number of people. With none, "You are in no group yet." With a group, "Check recipes against": "Only my rules" or one of the groups, as radio chips; the pick is saved at once and a status line says what the checks use now.
- **`/account/groups/{id}`** (`GroupPage`): the title is the name. Under it, a name field with "Save"; "People in this group" (a row per person, with "Remove" for everyone but the member themselves); "Extra food rules" (the diet, allergens and ingredients to avoid, the same controls as the [food rules page](food-rules.md), with the line "For people this group cooks for who don't use the app. Each member's own rules count too; they are not shown here." and one "Save"); "Add people", a search field over the names of all members who are not in the group yet, each with "Add"; "Leave group" (with a line that leaving as the last person deletes the group); "Delete group", which asks first. Any member of a group may do all of it: they could remove every other member anyway. After "Remove" the keyboard focus lands on the next row's button, else the row before it, else the search field. "Add" and "Remove" say what happened in a status line.
- Every text is in `Strings.resx` and `Strings.nl.resx`. Buttons are at least 44 px high, and the pages meet WCAG 2.2 AA in the light and dark theme (axe-core, 360 px and desktop).

A group page of a group the member is not in, or that was deleted, says "This group is not there any more."

## Food rules of a group

A member's checks (the card mark, the "Fits" filter, the recipe page, the fitting variation and cooking mode) use their own [food rules](food-rules.md) plus the rules of one group, their **default group**. No default group means the member's own rules only, as before.

```mermaid
flowchart LR
    Mine["My own rules"] --> Merge
    Extra["The group's extra rules"] --> Part["Group part"]
    Others["Diet, allergens and avoided ingredients of every other member"] --> Part
    Part --> Merge["Checked rules: strictest diet, all allergens, all avoided ingredients"]
    Merge --> Checks["Mark, Fits filter, warnings, fitting variation, cooking mode"]
```

- **The group part** is the group's extra rules and the diet, avoided allergens and avoided ingredients of the other members of the default group (`GroupRuleSource`). The member's own rules are not in it, so the part does not change when the member saves their own rules. The strictest diet wins (`FoodRuleMerge.Strictest`: Vegan before Vegetarian), allergens add up, and an ingredient avoided in two places is one rule. **Dislikes stay personal**: no group has them.
- **Unnamed, not hidden:** in a group of two, the group part is the other member's rules, so the caller may guess whose they are. The texts on the food rules page and the groups page say so. `GET /api/v1/me/checked-food-rules` gives `{mine, group}` where `group` is `{groupId, groupName, diet, avoidAllergens, avoidIngredients}`. It never says which member a rule comes from. An ingredient the caller may not see (only someone's draft uses it) is left out of it, as no recipe the caller can open has it. A member who left the app has no rules and no membership, so they drop out.
- **Warnings** name the group: "Leave out: pork and beef mince (rule of group Home)". When the member's own rules avoid the line too, it reads as it does without a group ("bread (gluten)"). A line that only the group avoids has the word "avoid" and the strike-through like any other (`LineCheck.FromGroup`, `FoodRuleReport.Of(CheckedFoodRules, …)`). With a default group the "Fits" switch reads "Fits food rules: me and {group}" and shows also for a member with no rule of their own.
- **The list** is checked on the server with the same merge (`RuleLookup` reads `GroupRuleSource`: 1 more small query on every list call, 4 more for a member with a default group; time not measured), so the card mark and the filter agree with the recipe page.
- **Extra rules:** `GET` and `PUT /api/v1/groups/{id}/food-rules` give and take the group's diet, allergens and avoided ingredients, with no dislikes (`GroupFoodRulesOrchestrator`). Only members read or save them (404 for anyone else), any member may save, and a save follows the same limits as a member's own rules (`FoodRulesRules.Check`: 50 ingredients, a known diet and allergens, no repeated ingredient). A save replaces what the member can see: a rule on an ingredient that only another member's draft uses stays, and counts toward the 50.
- **The default group:** `GET` and `PUT /api/v1/groups/default` read and save `{groupId}` (`null` is "only my rules"; 404 for a group the caller is not in). Making a group sets it as the creator's default when they have none. Being added to a group never changes a member's default. Leaving or being removed, deleting the group, and leaving the app set it back to "only my rules". The default belongs to the account, so it is the same on every device.
- **On the device:** `FoodRulesStore` holds both parts in memory only and forgets them at sign-out, like the member's own rules. They are read at the first page that needs them. A change on a group page or the groups page marks them old (`Invalidate`), so the next page reads them again. A groupmate's change to their own rules shows at the member's next start. The privacy line on the food rules page says the rules also count, without a name, in the checks of the people in the member's groups, and that in a small group they may guess whose they are.
- **Never logged:** a rule, an allergen, a diet or a group name is in no log, span or metric. A refused group call logs the group id and the name of the broken rule.

## Rules

- **Who:** only a member of a group reads or changes it. Anyone else gets 404, the same as for no such group, so it does not show that the group exists.
- **Names:** `GET /api/v1/members` gives the id and display name of every active member, to any signed-in member, for the "Add people" picker. It has no email address and no member who left. Adding someone who is in the group already changes nothing. Adding someone who does not exist or left is 400.
- **Leaving a group**, or being removed from one, takes the membership away. The last member to go takes the group with them: no group stays without people.
- **Leaving the app** takes the member out of every group in the same transaction ([Accounts](accounts.md#leaving)), so their recipes move from the others' start screens to Find, and clears their default group.
- **Names** need not be unique, and a member may be in any number of groups.

## API

All calls need a signed-in member (401 otherwise) and a JSON body where one is sent.

| Call | Does |
|---|---|
| `GET /api/v1/groups` | The caller's groups by name, each with its members' ids and names |
| `POST /api/v1/groups` | `{"name"}`: makes a group with the caller in it. 201 with the group, 400 for a bad name |
| `GET /api/v1/groups/{id}` | One group, or 404 |
| `PUT /api/v1/groups/{id}` | `{"name"}`: renames it. 400 for a bad name, 404 |
| `DELETE /api/v1/groups/{id}` | Deletes the group with its members: 204, or 404 |
| `POST /api/v1/groups/{id}/members` | `{"userId"}`: adds a member and gives the group. 400 for a member who does not exist or left, 404 |
| `DELETE /api/v1/groups/{id}/members/{userId}` | Takes a member out: 204, also for one who is not in it, 404 for a caller who is not in the group |
| `DELETE /api/v1/groups/{id}/members/me` | The caller leaves: 204, or 404 |
| `GET /api/v1/members` | Every active member's id and name |
| `GET`, `PUT /api/v1/groups/{id}/food-rules` | The group's extra rules: `{diet, avoidAllergens, avoidIngredients}` (no dislikes). 400 for a broken rule, 404 for a non-member |
| `GET`, `PUT /api/v1/groups/default` | The caller's default group `{groupId}`, or `null` for only their own rules. 404 for a group the caller is not in |
| `GET /api/v1/me/checked-food-rules` | The caller's own rules and the part of their default group (see [Food rules](food-rules.md#api)) |

A refused call is logged with the group id and the reason, never a name and never who called (`GroupEndpoints`).

## Data

```mermaid
erDiagram
    Groups ||--o{ GroupMembers : "has"
    Users ||--o{ GroupMembers : "is in"
    Groups ||--o{ GroupFoodRules : "has"
    Groups {
        int Id PK
        string Name "1 to 60 characters"
        datetime CreatedAt
        int Diet "extra diet, empty for none"
    }
    Users {
        int DefaultGroupId "empty for only my rules"
    }
    GroupFoodRules {
        int Id PK
        int GroupId FK
        int Kind "1 avoid ingredient, 3 avoid allergen"
        int IngredientId FK
        int Allergen "one flag"
    }
    GroupMembers {
        int Id PK
        int GroupId FK
        int UserId FK
        datetime AddedAt
    }
```

`GroupMembers` has a unique index on the group and the member, and an index on the member. The database deletes a group's rows with the group. A member's own row stays when they leave, so the code deletes their memberships and the groups left empty ([Accounts](accounts.md#leaving)). The migration `AddGroups` only adds the two tables, so the release before it runs on the new schema ([Migrations](../migrations.md)).

`GroupFoodRules` is like `FoodRules` without dislikes: a check constraint keeps each row to what its kind needs, two unique filtered indexes keep one row per group and ingredient and one per group and allergen, the foreign key to `Groups` cascades and the one to `Ingredients` restricts. `Users.DefaultGroupId` has no foreign key: adding a column with one means a rebuild of `Users` on SQLite. The code clears it (leaving, removing, deleting, leaving the app), and the checks also need the membership, so an old id points at nothing (ids are never reused, the keys are `AUTOINCREMENT`). The migration `AddGroupFoodRules` adds one table and two empty columns, so the release before it runs on the new schema.

## Tests

`GroupsApiTests` (create, names, who may read and change, add twice, add a member who left, remove, leave, delete, the member names without email), `GroupListsTests` (home, Find and the cook filter follow the groups, leaving a group or the app), `GroupsMigrationTests`, `SessionTests` (401 on every call), and `GroupRulesTests` in the Lib tests. For the food rules: `GroupFoodRulesTests` (extra rules, the default in each case, the group part, the list mark and filter), `GroupFoodRulesMigrationTests`, `FoodRulesPrivacyTests` (nothing logged), `FoodRulesStoreTests` and, in the Lib tests, `GroupFoodRulesTests` (merge, source of a line, fitting variation).

## Files

- `src/RSipe.DAL/Entities/Group.cs`, `GroupMember.cs`, `GroupFoodRule.cs`, `User.cs`, `RSipeDbContext.cs`, `Migrations/*_AddGroups.cs`, `Migrations/*_AddGroupFoodRules.cs`
- `src/RSipe.Lib/Groups/` (`GroupRules`, `GroupPaths`, `DefaultGroup` and the bodies), `src/RSipe.Lib/Food/` (`CheckedFoodRules`, `GroupFoodRulePart`, `GroupFoodRulesSave`, `FoodRuleMerge`, `FoodRuleReport`, `FoodRuleCheck`, `LineCheck`), `RSipeJsonContext.cs`
- `src/RSipe.App/Groups/GroupOrchestrator.cs`, `GroupFoodRulesOrchestrator.cs`, `GroupEndpoints.cs`, `GroupOutcome.cs`, `src/RSipe.App/Hosting/DatabaseExtensions.cs`
- `src/RSipe.App/Food/GroupRuleSource.cs`, `RuleLookup.cs`, `FoodRulesOrchestrator.cs`, `FoodRulesEndpoints.cs`
- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (`Groupmates`, `Filter`, `CooksAsync`), `src/RSipe.App/Login/AccountOrchestrator.cs` (`RemoveAsync`)
- `src/RSipe.Client/Pages/GroupsPage.razor`, `GroupPage.razor`, `FoodRulesPage.razor`, `Pages/AccountPage.razor`
- `src/RSipe.Client/Components/GroupMemberRow.razor`, `FoodRuleFields.razor`, `FoodRuleBlock.razor`, `FoodText.cs`, `RecipeFilterPanel.razor`, `Services/GroupApi.cs`, `AccountApi.cs`, `FoodRulesStore.cs`
