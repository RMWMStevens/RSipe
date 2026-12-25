# Search speed

How fast the [search](search.md) answers on the server, and what the query plans use. The rest of the search is in [Search and filters](search.md).

A search must answer in under 100 ms on 2000 recipes of 15 ingredient lines each. Measured on 8 Dec 2026 on a Release publish on the development PC, with 10 members and 2000 recipes (20 calls per shape, after a warm-up, timed by the caller): the slowest call was 59 ms (the whole list with no parameters, 267 KiB), the slowest of the others 25 ms, and the medians were 4 to 13 ms.

The plans (`EXPLAIN QUERY PLAN`) show what is and is not served by an index:

- The text match scans `Recipes` (`instr` on `NameNormalized`): no ordinary index serves a match inside a word. A recipe's ingredient lines are looked up through `IX_RecipeIngredients_RecipeId`.
- One cook and `by=mine` use `IX_Recipes_AuthorId`. Must have and Leave out look up the lines through `IX_RecipeIngredients_RecipeId`, one lookup per recipe. `by=home` and `by=others` are measured below (14 Dec 2026).
- Types and ready-in are plain checks on the scanned rows.
- The cook list reads `Users`, with one lookup through `IX_Recipes_AuthorId` per member.
- For rules that a variation code answers, a list call also checks the variation that each breaking recipe opens in ([The list's marks](food-rules-details.md#the-lists-marks)). After the list query it reads the author's and the members' variations of those recipes, then the lines of the recipes that have one, and sometimes their ratings. The check runs in memory. With `fits=1` the list query also has an `EXISTS` on each variation table, and rows are dropped after the check.
- Every list call reads the caller's [food rules](food-rules.md) (one small query, after 0 to 4 for [who's eating](whos-eating.md)) and marks each recipe with one `EXISTS` over its lines and their ingredients. Measured on 10 Dec 2026 on the same kind of data (2000 recipes, 10 members, 50 calls, medians): the whole list took 10.4 to 11.9 ms on `main`, 12.3 to 13.3 ms for a member without rules and 18.2 to 20.2 ms for a member with rules (slowest call 72.8 ms); `fits=1` took 14 ms (294 recipes back). Since the [swaps](swaps.md#the-recipe-list), a call with rules reads one more small query (the ingredients that have a fitting swap) and runs three `EXISTS` per recipe instead of one. Measured on 15 Dec 2026 (2000 recipes, 50 calls, medians): 29 to 31 ms on `main` and 42 ms on the branch for a member with rules, 17 to 30 ms for a member without rules, and 44 to 50 ms with `fits=1` (1522 recipes back). A second query for `fitsWithSwaps` over the marked recipes only took 66 ms, so the three `EXISTS` stay. Since [cooked meals](cooked-meals.md#data-and-calls), a list call also runs one subquery per recipe for the last day eaten; the people eating come with the rules read. Not measured.

### With translated names and groups (14 Dec 2026)

Measured on 14 Dec 2026 with `20261214-time-search.mjs` (a newer copy of the 8 Dec script, in the `projects/rsipe/20261214-seen-nearby-server-photos-telemetry/` folder of the owner's RS.AI notes, not in this repo) on a Release publish with `contentStamp`, on the development PC with other work running. The data is the same kind as before (2000 recipes of 15 lines, 10 members, 20 calls per shape after a warm-up) plus one group of 4 members, 30 pins, every recipe written in Dutch, and, in the second column, a stored English name for each recipe (`TextTranslations`, which the text match checks with an `EXISTS` and the list reads for the translated name). Medians in ms, the slowest of 20 calls in brackets:

| Call | No translations | Translated names |
|---|---|---|
| whole list, no parameters (1909 recipes, 608 KiB) | 44 (94) | 56 (94) |
| text, one word | 25 (27) | 28 (36) |
| text, a word of the translated name | 24 (26) | 28 (30) |
| text, 100 characters of short words (matches all) | 73 (82) | 71 (107) |
| `by=home` (own, pinned and group; 808 recipes) | 23 (26) | 20 (31) |
| `by=home` with text | 19 (22) | 18 (21) |
| `by=others` (1121 recipes) | 23 (29) | 22 (28) |
| one cook, types, ready in, must have, leave out | 12 to 31 (17 to 39) | 12 to 32 (17 to 39) |

The translated names add 0 to 12 ms to the medians. In 4 of the 9 runs, one to three calls took 0.3 to 1.5 s, each time on other shapes: most likely noise from other work on the PC (not proven). A publish of `main` of that day, still without `contentStamp`, measured the same medians (whole list 49 to 54 ms). The field adds about 5% to a list answer (577 to 608 KiB for the whole list), before compression.

⚠️ UNCERTAIN: the whole list and the 100-character texts have medians of 44 to 73 ms and, in some runs, a slowest call over the 100 ms budget, against 4 to 13 ms medians on 8 Dec. The cause is not measured here (the [photo lookups and the translated names](#photo-joins-and-one-parameter-id-lists-18-dec-2026) were measured later and are fixed): the list now holds the views, the pin and the stored names per recipe, and 1909 recipes is an answer 2 times as big as before. The start screen asks `by=home`: 20 to 23 ms here, 26 to 32 ms on 18 Dec with a photo on each recipe (requires human review).

### Photo joins and one-parameter id lists (18 Dec 2026)

Two costs of the whole list were measured on 18 Dec 2026 and fixed in `RecipeOrchestrator.List.cs` (the data has a dish photo on every recipe, so the list is bigger than on 14 Dec):

- **Photos:** EF wrote six subqueries on `RecipePhotos` for each recipe (box check, box name, the dish photo's name twice, and its width and height). The query now joins the dish photo and the box photo once each (`LEFT JOIN`, through `IX_RecipePhotos_RecipeId_Kind`, which is unique: a recipe has one photo of each kind at most). In memory the list SQL took 6.7 ms before and 4.9 ms after.
- **Parameters:** EF 10 sends `List.Contains` as one SQL parameter per value. The query for the translated names sent up to 2000 ids that way, and Microsoft.Data.Sqlite binding 2000 named parameters cost about 19 ms (the same SQL with ids bound by position took 1.6 ms; that the app's 19 ms is the same cost is inferred). `EF.Parameter(ids)` sends the ids as one JSON text (`json_each(@ids)`). The same is done for each search word's ingredient ids. The global setting `UseParameterizedCollectionMode` stays off: it would change every query, and the other `Contains` lists hold a few ids, except in the [admin's ingredient calls](admin-ingredients.md), which send the ids of every recipe that uses the ingredient.

Measured with `20261218-time-list-photos.mjs` (the `projects/rsipe/20261218-recipe-list-photo-lookups/` folder of the owner's RS.AI notes, not in this repo) on Release publishes of `main` and of the branch, taken in turn in one session on the development PC with other work running: 2000 recipes of 15 lines, 10 members, a group of 4, 30 pins, a translated name and a dish photo on each recipe, a box photo on every 10th. 20 calls per shape after a warm-up, 3 runs per build; medians in ms, the slowest call of the runs in brackets:

| Call | `main` | Branch |
|---|---|---|
| whole list (1909 recipes, 871 KiB) | 68 to 71 (109 to 125) | 41 to 44 (89 to 100.1) |
| `by=home` (807 recipes) | 32 to 34 (47 to 58) | 26 to 32 (37 to 41) |
| `by=others` (1122 recipes) | 41 to 44 (54 to 64) | 29 to 41 (32 to 44) |
| text, one word | 31 to 41 (43 to 45) | 24 to 28 (36 to 42; 1145 once) |
| text, 100 characters of short words | 84 to 101 (143 to 150; 1170 once) | 45 to 64 (61 to 91) |

The whole list's slowest call is not reliably under the 100 ms budget: 90, 100.1 and 89 ms in the three branch runs. The one-word text and the 100-character text are no slower on the branch, so the search words use `EF.Parameter` too. A call of 1.1 to 1.2 s showed up once on each build, on a different shape: most likely noise from other work on the PC (not proven).

### Ingredient list and translated names (22 Dec 2026)

- **The ingredient list** (`GET /api/v1/ingredients`) keeps a checked ingredient, or one that a recipe the caller sees uses (`VisibleIngredients`). The query for an unchecked one starts at the lines and changes that use it, so it does not go through every recipe for every ingredient.
- **The translated name:** the text match looks at the `name` translations only. They are the only ones that store a normalized text, so the answer is the same, without the step texts.

Measured with `20261222-time-ingredients-and-search.mjs` (the `projects/rsipe/20261222-speed-review-round-trips/` folder of the owner's RS.AI notes, not in this repo) on Release publishes of `main` and of the branch on the development PC: 2000 recipes, 10 members, 10 translated steps per recipe, 60 ingredients with unchecked labels, 20 calls per shape, A B B A, every answer the same. Medians in ms of the two runs:

| Call | `main` | Branch |
|---|---|---|
| ingredient list (313 rows) | 122 to 128 | 6 |
| text, one word | 37 to 39 | 32 to 34 |
| text, a word of the translated name | 37 to 39 | 32 |

### Variation marks (25 Dec 2026)

[The variation check](food-rules-details.md#the-lists-marks) costs time for a member whose rules a variation code answers. Measured with `20261225-time-list-variations.mjs` (the `projects/rsipe/20261225-list-counts-a-variation/` folder of the owner's RS.AI notes, not in this repo) on Release builds (`dotnet build`, not a publish) of `main` and of the branch on the development PC: 2000 recipes of 15 lines, 400 with an author's Vegan or Dairy free variation and 200 with a member's. A vegan who avoids milk is close to the worst case: 1907 of the 1912 recipes break these rules. 50 calls per shape after a warm-up, 6 runs per build, A B B A; the medians in ms, lowest to highest run:

| Call | `main` | Branch |
|---|---|---|
| a member without rules | 45 to 46 | 45 to 46 |
| rules no variation code answers (eggs) | 49 to 70 | 57 to 71 |
| vegan and milk, whole list | 43 to 63 | 72 to 76 |
| vegan and milk, `by=home` | 28 to 29 | 44 to 47 |
| vegan and milk, `fits=1` (`main` 19 recipes back, branch 282) | 20 | 53 to 54 |

The first two send as many database queries as `main` (6 and 7); the vegan's calls send 11 instead of 7. Single calls sometimes pass 100 ms on both builds.

### The typo rule (25 Dec 2026)

A [corrected word](more-filters.md#typo-tolerance) is the slowest one-word search. A word of 4 letters or more that the catalogue does not hold is looked up in the recipe names and their translations, each read stopping at the first row that holds it. A word that is nowhere costs both scans in full, and the call then reads all visible names once for the known words.

Measured with `20261225-time-tags-and-filters.mjs` (the `projects/rsipe/20261223-more-tags-and-filters/` folder of the owner's RS.AI notes, not in this repo) on Release publishes of `main` and of the branch on the development PC: 2000 recipes, medians in ms:

| Call | `main` | Branch |
|---|---|---|
| a known word | 28 to 37 | 33 to 34 |
| a corrected typo | 22 to 30 (finds nothing) | 53 to 87 |
| two words that are nowhere | 26 to 30 | 53 to 77 |
| three words that are nowhere | 26 to 30 | 74 to 77 |

Single calls sometimes pass 100 ms on both builds, from other work on the PC.

When a library of tens of thousands of recipes makes the scan slow, the next step is a full-text index (FTS5).

### Diet and allergen filters (25 Dec 2026)

Measured with the same script and `--diet` on Release publishes of `main` and of the branch, 3 runs each in turn: 2000 recipes, half of them of labelled vegan lines, 500 of those with a meat line and a vegan variation, 250 with a butter line that has a swap. 20 calls per shape; the medians in ms, lowest to highest run:

| Call | `main` | Branch |
|---|---|---|
| the whole list | 44 to 56 | 43 to 46 |
| `by=home` | 28 to 35 | 27 to 28 |
| `diet=1` (1015 recipes back) | | 55 to 57 |
| `diet=3` | | 33 |
| without milk | | 43 to 45 |
| `by=home`, without gluten and milk | | 30 to 31 |
| `diet=1` and without all 14 | | 50 to 54 |

`diet=1` also checks the variations of the recipes that need one in memory, the same work as a vegan's [variation marks](#variation-marks-25-dec-2026). Single calls sometimes pass 100 ms on both builds, in these runs up to 2.0 s on `main` and 0.7 s on the branch, on shapes with and without the filters. In an earlier run with such calls the slowest database command took 18 ms.

### Last cooked (25 Dec 2026)

Measured with the same script and `--cooked` on Release publishes of `main` and of the branch, 2 runs each in turn: 2000 recipes, 200 cooked rows for each of the 4 group members. 20 calls per shape; the medians in ms:

| Call | `main` | Branch |
|---|---|---|
| the whole list | 44 to 45 | 44 to 47 |
| `by=home` | 28 to 31 | 28 to 29 |
| `cooked=1` | | 31 |
| `cooked=2` | | 28 to 29 |
| `by=home&cooked=2` | | 21 |

## Files

- `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs` (the list query), `RecipeOrchestrator.Fit.cs` (the variation check), `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (`VisibleIngredients`), `src/RSipe.DAL/` (the indexes)
