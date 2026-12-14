# Search speed

How fast the [search](search.md) answers on the server, and what the query plans use. The rest of the search is in [Search and filters](search.md).

A search must answer in under 100 ms on 2000 recipes of 15 ingredient lines each. Measured on 8 Dec 2026 on a Release publish on the development PC, with 10 members and 2000 recipes (20 calls per shape, after a warm-up, timed by the caller): the slowest call was 59 ms (the whole list with no parameters, 267 KiB), the slowest of the others 25 ms, and the medians were 4 to 13 ms.

The plans (`EXPLAIN QUERY PLAN`) show what is and is not served by an index:

- The text match scans `Recipes` (`instr` on `NameNormalized`): no ordinary index serves a match inside a word. A recipe's ingredient lines are looked up through `IX_RecipeIngredients_RecipeId`.
- One cook and `by=mine` use `IX_Recipes_AuthorId`. Must have and Leave out look up the lines through `IX_RecipeIngredients_RecipeId`, one lookup per recipe. `by=home` and `by=others` are not measured.
- Types and ready-in are plain checks on the scanned rows.
- The cook list reads `Users`, with one lookup through `IX_Recipes_AuthorId` per member.
- Every list call reads the caller's [food rules](food-rules.md) (one small query) and marks each recipe with one `EXISTS` over its lines and their ingredients. Measured on 10 Dec 2026 on the same kind of data (2000 recipes, 10 members, 50 calls, medians): the whole list took 10.4 to 11.9 ms on `main`, 12.3 to 13.3 ms for a member without rules and 18.2 to 20.2 ms for a member with rules (slowest call 72.8 ms); `fits=1` took 14 ms (294 recipes back).

When a library of tens of thousands of recipes makes the scan slow, the next step is a full-text index (FTS5).

## Files

- `src/RSipe.App/Recipes/RecipeOrchestrator.cs` (the list query), `src/RSipe.DAL/` (the indexes)
