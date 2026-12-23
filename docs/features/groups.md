# Groups

A member can make a group, such as "Home", and invite the people they cook with. A person counts in a group only after they accept the invite ([Invitations](#invitations)). The recipes of the people in a group show on the start screen, and [Find](find.md) lists everyone else. A group never hides a recipe: every member still sees every published recipe, and anyone can open one by its link or from Find. Groups only change which list a recipe is on. A group can also hold food rules for the people it cooks for, and a member can check recipes against one group's rules next to their own ([Food rules of a group](group-food-rules.md)).

## The lists

```mermaid
flowchart TD
    Recipe["A recipe"] --> Mine{"Mine, or I pinned or added it?"}
    Mine -->|yes| Home["Start screen"]
    Mine -->|no| Pub{"Published?"}
    Pub -->|no| Hidden["Seen by its author only"]
    Pub -->|yes| Share{"Its author and I both accepted a group we share?"}
    Share -->|yes| Home
    Share -->|no| Find["Find page"]
```

The server decides: `RecipeOrchestrator.Filter` builds "the members who share a group with the caller" (`Groupmates`) from the accepted rows of `GroupMembers` (both sides must have accepted), and `by=home` and `by=others` use it ([API](search-api.md#api)). A member in two shared groups counts once. [Personal notes](personal-notes.md) for "My groups" and the stars shown by name on [ratings](ratings.md) use the same rule (`GroupmateIds`). A search or filter on either page works inside its set. The cook filter of Find (`GET /api/v1/recipes/cooks`) leaves out the same members, so it offers only people whose recipes are on Find. The start screen keeps its list on the device as before ([Recipes](recipes.md#the-start-screen-and-fast-start)): the next fresh list replaces it, so a change in a group shows when the start screen opens. The device also keeps a full copy of each of these recipes ([Offline recipes](offline-recipes.md)).

## The pages

- **Account page:** a "Groups" row opens `/account/groups`. While invitations wait, the row says "· 1 invitation" or "· {n} invitations" (`AccountPage` reads the count of `InvitationStore`, which comes with `/api/v1/me`; the row makes no call of its own).
- **`/account/groups`** (`GroupsPage`): the intro, an "Invitations" section when any wait (below), "New group" (a [sheet](sheets.md) with a name field, 1 to 60 characters after trimming, then "Create", which opens the new group), and the member's groups by name, each a link card with its number of people who accepted. After Accept or Decline the keyboard focus moves to the page title, because the clicked button is gone, and after Close on the new group form to "New group". With none, "You are in no group yet." With a group, "Check recipes against": "Only my rules" or one of the groups, as radio chips; the pick is saved at once, a [short message](short-messages.md) says what the checks use now (as one says that an invitation is accepted or declined), and a [Who's eating](whos-eating.md) pick is cleared.
- **`/account/groups/{id}`** (`GroupPage`): the title is the name. Under it, a name field with "Save" (read out as "Save: Group name", and the other one as "Save: Extra food rules"; after a save the button shows a check mark and "Saved" for 2 seconds, and a hidden status region that is always in the page says "Name saved." until the name is typed again; see [Save button](save-button.md)); "People in this group" (a row per person, "Invited" next to one who has not accepted, and "Remove" for everyone but the member themselves (known from `AccountStore.MemberId`; while that is unknown, no row has Remove); on an invited row it takes the invite back); "Add people", a search field over the names of all members who are not in the group yet, each with "Add" (it sends an invite); "Food rules of the others here" (`GroupPeopleRules`, below); "Extra food rules" (the diet, allergens and ingredients to avoid, the same controls as the [food rules page](food-rules.md), with the line "For people this group cooks for who don't use the app. The rules of each member who shares them count too." and one "Save", which shows "Saved" the same way and says "Extra food rules saved." in a hidden status region); "Leave group" (with a line that leaving as the last person deletes the group with its food rules and week plan; only that person is asked first, others leave at once); "Delete group", which asks first. Any member who accepted may do all of it: they could remove every other member anyway. After "Remove" the keyboard focus lands on the next row's button, else the row before it, else the search field. After "Add" it lands on the next person's "Add", else the one before, else the search field when it holds text, else the heading "Add people" (the search field is gone then); when the search hides that person, the search field. "Add" and "Remove" say what happened in a [short message](short-messages.md), and a search that finds no one says so in a status region. After "Leave group" or "Delete group", the Groups page says "You left {name}." or "{name} removed." to a screen reader (`GroupApi.SaidNext`). A button that is off while its call runs keeps the focus ([Focus rings](focus-and-long-press.md#a-control-that-is-off-during-its-call)): a failed "Remove" or "Leave group" leaves it on that button, and after a failed "Delete" it goes to the question's "Keep it" (`GroupPage.razor`).
- Every text is in `Strings.resx` and `Strings.nl.resx`. Buttons are at least 44 px high, and the pages meet WCAG 2.2 AA in the light and dark theme (axe-core, 360 px and desktop).
- On a wide window (840 x 480 px or more) the groups page puts "New group", the errors, the invitations and the groups in the left column and "Check recipes against" in the right one, and one group's page puts the name, the people, "Add people" and the others' rules left and the extra rules, Leave and Delete right; "Add people" stands right after the people on every size ([Wide layout](wide-layout.md#the-other-pages)). Below that size the pages keep their column.

A group page of a group the member is not in, or that was deleted, shows an icon, "This group no longer exists." and a "Groups" button to `/account/groups`.

## Food rules of a group

A group can hold extra rules for people who don't use the app, and its members who share their rules count in each other's checks, with their dislikes named: see [Food rules of a group](group-food-rules.md). Which group or people count is the pick of [Who's eating](whos-eating.md); without a pick it is the member's default group.

## Invitations

```mermaid
stateDiagram-v2
    [*] --> Invited: a member adds the person
    Invited --> Member: accepts
    Invited --> [*]: declines, or a member takes the invite back
    Member --> [*]: leaves, or is removed
```

Adding a person never puts them in the group. It makes an invite: a `GroupMembers` row with an empty `AcceptedAt`. An invited person counts for nothing: they are no groupmate (start screen, Find and the cook filter), their rules are in no check, and the group is closed to them (404 on every group call, `IsMemberAsync` means "accepted"). Others see only their name, marked "Invited". There is no mail: the Groups row on the account page and the "Invitations" section of `/account/groups` say that an invite waits, as do the start screen and the account button, and a push ([Group invitation notices](group-invitation-notices.md)).

- **The invitation** shows the group name and the names of the people who accepted, and nothing else (`GroupInvitation`): no rule, no invited person. "Accept" and "Decline" sit next to it.
- **Accept** (`POST /api/v1/groups/{id}/members/me/accept`) sets `AcceptedAt`, makes the group the default when the person has none, and returns the group. A person who is in the group already stays as they are; a person who was never invited gets 404.
- **Decline**, and taking an invite back, use `DELETE …/members/{userId}`: an invited caller may remove only their own row. A group with no accepted member goes with its invites.
- **The first member** of a group is the creator, who accepted by making it.

## Rules

- **Who:** only a member who accepted a group reads or changes it. Anyone else, an invited person too, gets 404, the same as for no such group, so it does not show that the group exists.
- **Names:** `GET /api/v1/members` gives the id and display name of every active member, to any signed-in member, for the "Add people" picker. It has no email address and no member who left. Adding someone who is in the group or invited already changes nothing. Adding someone who does not exist or left is 400.
- **Leaving a group**, or being removed from one, takes the membership away. The last accepted member to go takes the group, and its invites, with them: no group stays without people.
- **Leaving the app** takes the member out of every group, invites included, in the same transaction ([Accounts](accounts.md#leaving)), so their recipes move from the others' start screens to Find, and clears their default group.
- **Names** need not be unique, and a member may be in any number of groups. A name holds no [link, email address or phone number](recipe-api.md#links-contact-details-and-invisible-characters) (400 with the rule; the pages show it).

## API

All calls need a signed-in member (401 otherwise) and a JSON body where one is sent.

| Call | Does |
|---|---|
| `GET /api/v1/groups` | The caller's groups by name, each with its members' ids, names and `accepted` (false while invited) |
| `POST /api/v1/groups` | `{"name"}`: makes a group with the caller in it. 201 with the group, 400 for a bad name, 429 over the [daily limit](recipes.md#daily-limits) |
| `GET /api/v1/groups/{id}` | One group, or 404 |
| `PUT /api/v1/groups/{id}` | `{"name"}`: renames it. 400 for a bad name, 404 |
| `DELETE /api/v1/groups/{id}` | Deletes the group with its members: 204, or 404 |
| `POST /api/v1/groups/{id}/members` | `{"userId"}`: invites a member and gives the group, and queues a push. 400 for a member who does not exist or left, 404, 429 over the [daily limit](recipes.md#daily-limits) |
| `DELETE /api/v1/groups/{id}/members/{userId}` | Takes a member or an invite out: 204, also for one who is not in it, 404 for a caller who has not accepted (an invited caller may remove only their own row) |
| `DELETE /api/v1/groups/{id}/members/me` | The caller leaves or declines: 204, or 404 |
| `GET /api/v1/groups/invitations` | The caller's invitations `[{groupId, name, acceptedNames}]` |
| `POST /api/v1/groups/{id}/members/me/accept` | The caller accepts: 200 with the group, or 404 when not invited |
| `GET /api/v1/groups/{id}/people-food-rules` | The rules of the other accepted, sharing members and the two gap lists, as in `checked-food-rules`, with their dislikes. 404 for anyone who has not accepted |
| `GET /api/v1/members` | Every active member's id and name (`accepted` is always true here: the field is shared with the group members) |
| `GET`, `PUT /api/v1/groups/{id}/food-rules` | The group's extra rules in the shape of the member's own rules (`diet`, `avoidAllergens`, `avoidIngredients`; the dislikes are empty and `shareWithGroups` means nothing here). 400 for a broken rule, 404 for a non-member |
| `GET`, `PUT /api/v1/groups/default` | The caller's default group `{groupId}`, or `null` for only their own rules. 404 for a group the caller is not in |
| `GET /api/v1/me/checked-food-rules` | The caller's own rules and the part of the others eating, without `eating` their default group (see [Food rules](food-rules-details.md#api)) |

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
        bool ShareFoodRules "default true"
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
        datetime AcceptedAt "empty while invited"
    }
```

`GroupMembers` has a unique index on the group and the member, and an index on the member. The database deletes a group's rows with the group, and its [week plan](week-plan.md) meals too. A member's own row stays when they leave, so the code deletes their memberships and the groups left empty ([Accounts](accounts.md#leaving)). The migration `AddGroups` only adds the two tables, so the release before it runs on the new schema ([Migrations](../migrations.md)).

`GroupFoodRules` is like `FoodRules` without dislikes: a check constraint keeps each row to what its kind needs, two unique filtered indexes keep one row per group and ingredient and one per group and allergen, the foreign key to `Groups` cascades and the one to `Ingredients` restricts. `Users.DefaultGroupId` has no foreign key: adding a column with one means a rebuild of `Users` on SQLite. The code clears it (leaving, removing, deleting, leaving the app), and the checks also need the membership, so an old id points at nothing (ids are never reused, the keys are `AUTOINCREMENT`). The migration `AddGroupFoodRules` adds one table and two empty columns, so the release before it runs on the new schema.

The migration `AddGroupConsent` adds `Users.ShareFoodRules` (default true, so every account shares until it switches off) and `GroupMembers.AcceptedAt`. It sets `AcceptedAt` to `AddedAt` for the earliest member of each group (the creator), so every group keeps one accepted member. The other rows stay invites: they accept again. It also clears `Users.DefaultGroupId` where the person has no accepted row in that group. A rollback to the release before it leaves the new schema in place: that release treats every row as a member and writes rows with an empty `AcceptedAt`, so a group made in that time has no accepted member and its people get 404 until the new release is back. The new release deletes an empty group only when an action touches it (a remove or leave in that group, or a member who leaves the app), never in a sweep over all groups (`GroupConsentMigrationTests`).

## Tests

`GroupsApiTests` (create, names, who may read and change, add twice, add a member who left, remove, leave, delete, the member names without email), `GroupListsTests` (home, Find and the cook filter follow the groups, leaving a group or the app), `GroupConsentTests` (an invited person sees nothing and counts for nothing, the invitations, accept and decline, the sharing switch, the people and gaps in the checks, the list mark), `GroupInviteRaceTests` (two adds of the same member at once: the lost one is swallowed; a save that fails for another reason still throws), `GroupConsentMigrationTests`, `GroupsMigrationTests`, `SessionTests` (401 on every call), `ContactTextApiTests` and `ContactTextClientTests` (a refused name), and `GroupRulesTests` in the Lib tests. The tests of the food rules are listed in [Food rules of a group](group-food-rules.md#tests).

## Files

- `src/RSipe.DAL/Entities/Group.cs`, `GroupMember.cs`, `GroupFoodRule.cs`, `User.cs`, `RSipeDbContext.cs`, `Migrations/*_AddGroups.cs`, `Migrations/*_AddGroupFoodRules.cs`, `Migrations/*_AddGroupConsent.cs`
- `src/RSipe.Lib/Groups/` (`GroupRules`, `GroupPaths`, `DefaultGroup`, `GroupInvitation`, `GroupMemberName` and the bodies), `src/RSipe.Lib/Food/` (`CheckedFoodRules`, `GroupFoodRulePart`, `GroupPersonRules`, `OtherReason`, `GroupFoodRulesSave`, `FoodRuleMerge`, `FoodRuleReport`, `FoodRuleCheck`, `LineCheck`), `RSipeJsonContext.cs`
- `src/RSipe.App/Groups/GroupOrchestrator.cs`, `GroupFoodRulesOrchestrator.cs`, `GroupEndpoints.cs`, `GroupOutcome.cs`, `src/RSipe.App/Hosting/DatabaseExtensions.cs`
- The files of the food rules are listed in [Food rules of a group](group-food-rules.md#files)
- `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs` (`Groupmates`, `Filter`, `CooksAsync`), `src/RSipe.App/Login/AccountOrchestrator.cs` (`RemoveAsync`)
- `src/RSipe.Client/Pages/GroupsPage.razor`, `GroupPage.razor`, `FoodRulesPage.razor`, `Pages/AccountPage.razor`
- `src/RSipe.Client/Components/GroupMemberRow.razor`, `GroupPeopleRules.razor`, `GroupText.cs`, `FoodRuleFields.razor`, `FoodRuleBlock.razor`, `FoodText.cs`, `RecipeFilterPanel.razor`, `Services/GroupApi.cs`, `AccountApi.cs`, `FoodRulesStore.cs`
