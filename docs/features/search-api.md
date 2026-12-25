# Search: matching and API

How the server matches a search against the recipes, and the parameters of `GET /api/v1/recipes`. What the user sees is in [Search and filters](search.md).

## How a search is matched

- The text is normalized as in [Recipe data](recipe-data.md#data) (`TextNormalizer`: lower case, no accents, spaces collapsed; an accent typed as a letter plus a combining mark, a zero-width space and a soft hyphen are dropped) and split into words. A word is a run of letters and digits of any script; any other character, an emoji too, ends it. So "kip, curry", "kip,curry", "(Kip) curry!" and "kip-curry" all search for the words `kip` and `curry`, and "100%" for `100`. A text that has no words, such as "%%", is no search and lists every recipe. Each word must be in the recipe's name, or in the Dutch or English name or plural of one of its ingredients, as part of a word: "kip" finds "Kippensoep" and a recipe with "kipfilet". Words may come in any order. Only the first 10 different words count, which keeps the query small: without that limit, a text of 41 one- and two-letter words took 87 ms at most (same method as in [Speed](search.md#speed), 9 Dec 2026).
- A recipe holds a word through the name text `Recipes.NameNormalized`, through the normalized machine translation of its name (`TextTranslations.TextNormalized`, see [Translations](translations.md)) or through an ingredient. The plurals have no normalized column, so the server reads the catalogue once per call and matches the words against the names and plurals in memory.
- The filters and the words all have to match. "Must have" needs every listed ingredient, "Leave out" none of them.
- A search lists the recipes that hold every word in their name first, then the others. Inside each group, the order the member picked with the sort button (newest first by default), see [Sorting](sorting.md). The server answers newest first, and the device sorts. The server also moves the name matches to the front in memory, with the same word check (`RecipeSorter.NameHolds`) as the device; it checks the name, and the machine translation of it, after normalizing. The Pinned row is hidden while a search or filter is on.
- A search starts from the page's recipes (`by=home` or `by=others`), both inside the recipes the member may see: published recipes and the member's own drafts. A draft of someone else never matches, whatever the search.
- **A typo is corrected when the word finds nothing.** A word of 4 letters or more that is in no known word is replaced by the nearest known words (`SearchWordCorrection`): the known words are the words of the names and machine name-translations of the recipes the caller may see, plus the names and plurals of the ingredients the caller may see, and a word is known when a known word holds it. The comparison is with the start of the known words, with Damerau slips (a wrong, missing, extra or swapped letter): one slip from 4 letters, two from 8. Only the nearest words stay, at most 3, in alphabetical order, and the search matches any of them. A word that is known is never changed, so a search never gains recipes for a word that already matched. What the member sees is in [More filters](more-filters.md#typo-tolerance).

## API

`GET /api/v1/recipes` answers the whole list without parameters (see [Recipe API](recipe-api.md)). All parameters are optional and are combined with AND. The answer is the same list of summaries. When the typo rule corrected a word, the corrections ride in a response header `X-RSipe-Corrected`, URL-escaped JSON of the shape `[{"typed":"spagetti","words":["spaghetti"]}]`; the body stays the plain list, so an app from before the rule reads the results without the line.

| Parameter | Value | Meaning |
|---|---|---|
| `q` | text, at most 100 characters | The search text. Ignored under two letters or digits; only the first 10 different words count |
| `by` | `home`, `others`, `mine`, or a member id | `home`: own recipes (drafts too), pinned or added ones and the published ones of [group](groups.md#the-lists) members. `others`: published recipes of the rest. `mine`: own recipes. A member id: that member's published recipes. No `by`: every recipe the member may see (old cached apps use it). Any other word gives 400 |
| `types` | the type flags as one number | Any of these types. 0 or an unknown flag gives 400 |
| `seasons` | the [season bits](seasons.md#the-values) as one number | Any of these seasons. 0 or an unknown bit gives 400 |
| `ready` | minutes, 1 to 10080 | Ready in at most this many minutes |
| `readymin` | minutes, 1 to 10080, not more than `ready` when both are given | Ready in at least this many minutes. Without it, nothing changes: older apps send `ready` only. A value over `ready` gives 400 |
| `with` | up to 10 ingredient ids, comma separated | The recipe has every one |
| `without` | up to 10 ingredient ids, comma separated | The recipe has none |
| `status` | `draft` or `published` | Only drafts (so only the caller's own), or only published recipes. Any other value gives 400 |
| `eating` | `me`, `g{id}` or `u{id},{id}` | Whose [food rules](whos-eating.md#how-the-pick-reaches-the-checks) mark, filter and count dislikes. Without it, the default group. 400 for another shape, 404 for a group or person that is not the caller's |
| `fits` | `1` (or `0`, which is the same as leaving it out) | The recipe does not break the caller's [food rules](food-rules.md): the list leaves out the recipes with `breaksRules`, except those with `fitsWithVariation` or `fitsWithSwaps` ([The list's marks](food-rules-details.md#the-lists-marks)). It also leaves out the recipes above the lowest [spice limit](highest-spice-level.md#the-list). Without rules it changes nothing. Any other value gives 400 |
| `spice` | a level number, 1 to 4 | The recipe's spice level is this one or lower (1 not spicy, 2 mild, 3 medium, 4 hot). A recipe without a level never matches. Another value gives 400 |
| `style` | a style number, 1 or 2 | The recipe's style is this one (1 easy, 2 fancy). A recipe without a style never matches. Another value gives 400 |
| `rating` | `3` or `4` | The average the card shows is at least this many stars (the raw average counts, so 2.95 matches `rating=3`). A recipe without ratings never matches. Another value gives 400 |
| `source` | source numbers, comma separated | The recipe's source is one of them (0 own, 1 website, 2 product). A repeated number counts once. Another value gives 400 |
| `diet` | 1 vegan, 2 vegetarian or 3 pescatarian | The recipe keeps to this diet, as written, with swaps or with a variation ([Diet and allergen filters](diet-and-allergen-filters.md)). Another value gives 400 |
| `allergens` | the allergen flags as one number | The recipe keeps none of these, in the same three ways. 0, an unknown flag or anything else gives 400 |
| `cooked` | `1` or `2` | Nobody of the people `eating` had the recipe in the last 4 weeks (1), or has a kept row of it, which means not in the last 12 months (2). See [Last cooked](more-filters.md#last-cooked). Another value gives 400 |

`GET /api/v1/recipes/cooks` lists the members of the cook filter: `[{"id":3,"name":"Bas"}]`, by name.

A value that is out of range, too long, too many or malformed answers 400 with ProblemDetails that names the parameter, such as "The search is not valid: ready is not a number of minutes from 1 to 10080." A repeated id in a list counts once. The server does not check that an ingredient is not in both `with` and `without`: such a query matches nothing. The server logs only the reason, as a warning like the other 400s (`Recipe list: search rejected, by is not mine, home, others or a member id`). The search text is in no app log and not in OpenObserve: the span shows the query string as `Redacted` ([Logging](logging.md#what-is-never-sent)), and `SearchApiTests` checks that no app log line holds it. Apache's own access log for rsipe.com does hold the query string of each request, so the search text of every search, on the start screen and on the Find page: both `CustomLog` lines of its vhost use the `combined` format, which logs the whole request line. Roel keeps it that way ([record 8 of Logging and monitoring](../decisions/20261207-logging-and-monitoring.md#8-may-apaches-access-log-for-rsipecom-keep-the-query-string)).

```mermaid
sequenceDiagram
    actor Member
    participant Page as Recipe list (Blazor)
    participant API as GET /api/v1/recipes
    participant DB as SQLite
    Member->>Page: types "kip"
    Page->>Page: waits 300 ms for the next key
    Page->>API: ?q=kip
    API->>API: RecipeQuery.TryParse
    API->>DB: the catalogue names and plurals
    API->>DB: recipes where name or ingredient holds the word
    API-->>Page: the summaries, name matches first
    Page->>Page: drops the answer when a newer search started
    Page-->>Member: "Recipes (3)" and the cards
```

## Files

- `src/RSipe.Lib/Recipes/RecipeQuery.cs`, `RecipeScope.cs`, `RecipeSorter.cs`, `Cook.cs`, `IngredientMatch.cs`, `RecipeStatus.cs`, `RecipePaths.cs`, `SearchWordCorrection.cs`, `SearchCorrection.cs` and `src/RSipe.Lib/Text/TextNormalizer.cs`
- `src/RSipe.App/Recipes/RecipeEndpoints.cs`, `RecipeOrchestrator.cs`, `RecipeOrchestrator.List.cs`, `RecipeOrchestrator.Fit.cs`
- `tests/RSipe.App.Tests/VariationFitListTests.cs`, `tests/RSipe.Lib.Tests/Recipes/RecipeQueryTests.cs`, `IngredientMatchTests.cs`, `SearchWordCorrectionTests.cs`, `tests/RSipe.App.Tests/SearchApiTests.cs`, `SearchFilterApiTests.cs`, `TagFilterApiTests.cs`, `TypoSearchApiTests.cs`, `Support/SearchApiBase.cs`
