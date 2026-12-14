# Groups

A member can make a group, such as "Home", and add the people they cook with. The recipes of the people in a group show on the start screen, and [Find](find.md) lists everyone else. A group never hides a recipe: every member still sees every published recipe, and anyone can open one by its link or from Find. Groups only change which list a recipe is on.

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

The server decides: `RecipeOrchestrator.Filter` builds "the members who share a group with the caller" (`Groupmates`) from `GroupMembers`, and `by=home` and `by=others` use it ([API](search.md#api)). A member in two shared groups counts once. A search or filter on either page works inside its set. The cook filter of Find (`GET /api/v1/recipes/cooks`) leaves out the same members, so it offers only people whose recipes are on Find. The start screen keeps its list on the device as before ([Recipes](recipes.md#the-start-screen-and-fast-start)): the next fresh list replaces it, so a change in a group shows when the start screen opens.

## The pages

- **Account page:** a "Groups" card opens `/account/groups`.
- **`/account/groups`** (`GroupsPage`): the intro, "New group" (a name field, 1 to 60 characters after trimming, then "Create", which opens the new group), and the member's groups by name, each a link card with its number of people. With none, "You are in no group yet."
- **`/account/groups/{id}`** (`GroupPage`): the title is the name. Under it, a name field with "Save"; "People in this group" (a row per person, with "Remove" for everyone but the member themselves); "Add people", a search field over the names of all members who are not in the group yet, each with "Add"; "Leave group" (with a line that leaving as the last person deletes the group); "Delete group", which asks first. Any member of a group may do all of it: they could remove every other member anyway. After "Remove" the keyboard focus lands on the next row's button, else the row before it, else the search field. "Add" and "Remove" say what happened in a status line.
- Every text is in `Strings.resx` and `Strings.nl.resx`. Buttons are at least 44 px high, and the pages meet WCAG 2.2 AA in the light and dark theme (axe-core, 360 px and desktop).

A group page of a group the member is not in, or that was deleted, says "This group is not there any more."

## Rules

- **Who:** only a member of a group reads or changes it. Anyone else gets 404, the same as for no such group, so it does not show that the group exists.
- **Names:** `GET /api/v1/members` gives the id and display name of every active member, to any signed-in member, for the "Add people" picker. It has no email address and no member who left. Adding someone who is in the group already changes nothing. Adding someone who does not exist or left is 400.
- **Leaving a group**, or being removed from one, takes the membership away. The last member to go takes the group with them: no group stays without people.
- **Leaving the app** takes the member out of every group in the same transaction ([Accounts](accounts.md#leaving)), so their recipes move from the others' start screens to Find.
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

A refused call is logged with the group id and the reason, never a name and never who called (`GroupEndpoints`).

## Data

```mermaid
erDiagram
    Groups ||--o{ GroupMembers : "has"
    Users ||--o{ GroupMembers : "is in"
    Groups {
        int Id PK
        string Name "1 to 60 characters"
        datetime CreatedAt
    }
    GroupMembers {
        int Id PK
        int GroupId FK
        int UserId FK
        datetime AddedAt
    }
```

`GroupMembers` has a unique index on the group and the member, and an index on the member. The database deletes a group's rows with the group. A member's own row stays when they leave, so the code deletes their memberships and the groups left empty ([Accounts](accounts.md#leaving)). The migration `AddGroups` only adds the two tables, so the release before it runs on the new schema ([Migrations](../migrations.md)).

## Tests

`GroupsApiTests` (create, names, who may read and change, add twice, add a member who left, remove, leave, delete, the member names without email), `GroupListsTests` (home, Find and the cook filter follow the groups, leaving a group or the app), `GroupsMigrationTests`, `SessionTests` (401 on every call), and `GroupRulesTests` in the Lib tests.

## Files

- `src/RSipe.DAL/Entities/Group.cs`, `GroupMember.cs`, `RSipeDbContext.cs`, `Migrations/*_AddGroups.cs`
- `src/RSipe.Lib/Groups/` (`GroupRules`, `GroupPaths` and the bodies), `RSipeJsonContext.cs`
- `src/RSipe.App/Groups/GroupOrchestrator.cs`, `GroupEndpoints.cs`, `GroupOutcome.cs`, `src/RSipe.App/Hosting/DatabaseExtensions.cs`
- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (`Groupmates`, `Filter`, `CooksAsync`), `src/RSipe.App/Login/AccountOrchestrator.cs` (`RemoveAsync`)
- `src/RSipe.Client/Pages/GroupsPage.razor`, `GroupPage.razor`, `Pages/AccountPage.razor`
- `src/RSipe.Client/Components/GroupMemberRow.razor`, `Services/GroupApi.cs`
