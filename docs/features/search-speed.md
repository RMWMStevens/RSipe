# Search speed

How fast the [search](search.md) answers on the server, and what the query plans use. The rest of the search is in [Search and filters](search.md).

A search must answer in under 100 ms on 2000 recipes of 15 ingredient lines each. Measured on 8 Dec 2026 on a Release publish on the development PC, with 10 members and 2000 recipes (20 calls per shape, after a warm-up, timed by the caller): the slowest call was 59 ms (the whole list with no parameters, 267 KiB), the slowest of the others 25 ms, and the medians were 4 to 13 ms.

The plans (`EXPLAIN QUERY PLAN`) show what is and is not served by an index:

- The text match scans `Recipes` (`instr` on `NameNormalized`): no ordinary index serves a match inside a word. A recipe's ingredient lines are looked up through `IX_RecipeIngredients_RecipeId`.
- One cook and `by=mine` use `IX_Recipes_AuthorId`. Must have and Leave out look up the lines through `IX_RecipeIngredients_RecipeId`, one lookup per recipe. `by=home` and `by=others` are measured below (14 Dec 2026).
- Types and ready-in are plain checks on the scanned rows.
- The cook list reads `Users`, with one lookup through `IX_Recipes_AuthorId` per member.
- Every list call reads the caller's [food rules](food-rules.md) (one small query) and marks each recipe with one `EXISTS` over its lines and their ingredients. Measured on 10 Dec 2026 on the same kind of data (2000 recipes, 10 members, 50 calls, medians): the whole list took 10.4 to 11.9 ms on `main`, 12.3 to 13.3 ms for a member without rules and 18.2 to 20.2 ms for a member with rules (slowest call 72.8 ms); `fits=1` took 14 ms (294 recipes back). Since the [swaps](swaps.md#the-recipe-list), a call with rules reads one more small query (the ingredients that have a fitting swap) and runs three `EXISTS` per recipe instead of one. Measured on 15 Dec 2026 (2000 recipes, 50 calls, medians): 29 to 31 ms on `main` and 42 ms on the branch for a member with rules, 17 to 30 ms for a member without rules, and 44 to 50 ms with `fits=1` (1522 recipes back). A second query for `fitsWithSwaps` over the marked recipes only took 66 ms, so the three `EXISTS` stay.

### With translated names and groups (14 Dec 2026)

Measured on 14 Dec 2026 with `20261214-time-search.mjs` (a newer copy of the 8 Dec script, in the `projects/rsipe/20261214-seen-nearby-server-photos-telemetry/` folder of the owner's RS.Claude notes, not in this repo) on a Release publish with `contentStamp`, on the development PC with other work running. The data is the same kind as before (2000 recipes of 15 lines, 10 members, 20 calls per shape after a warm-up) plus one group of 4 members, 30 pins, every recipe written in Dutch, and, in the second column, a stored English name for each recipe (`TextTranslations`, which the text match checks with an `EXISTS` and the list reads for the translated name). Medians in ms, the slowest of 20 calls in brackets:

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

The translated names add 0 to 12 ms to the medians. In 4 of the 9 runs, one to three calls took 0.3 to 1.5 s, each time on other shapes: most likely noise from other work on the PC (not proven). A publish of `main`, which has no `contentStamp`, measured the same medians (whole list 49 to 54 ms). The field adds about 5% to a list answer (577 to 608 KiB for the whole list), before compression.

⚠️ UNCERTAIN: the whole list and the 100-character texts have medians of 44 to 73 ms and, in some runs, a slowest call over the 100 ms budget, against 4 to 13 ms medians on 8 Dec. The cause is not measured here: the list now holds the views, the pin and the stored names per recipe, and 1909 recipes is an answer 2 times as big as before. The start screen asks `by=home`, which stays at 20 ms (requires human review).

When a library of tens of thousands of recipes makes the scan slow, the next step is a full-text index (FTS5).

## Files

- `src/RSipe.App/Recipes/RecipeOrchestrator.List.cs` (the list query), `src/RSipe.DAL/` (the indexes)
