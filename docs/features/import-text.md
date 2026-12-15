# Recipe import: reading text

How the recipe import reads text: the headings of a pasted recipe, one ingredient line, the US units, the save limits, and the grams per cup. The link and text tabs, the safe fetch, the JSON-LD reader and the Import screen are in [Recipe import](import.md). The text import and the link import share this code, in `RSipe.Lib.Import`.

## How the text import reads text

`RecipeTextParser` looks for headings in Dutch and English: ingredients (`Ingrediënten`, `Ingredient`, `Ingredients`, `Benodigdheden`, `Boodschappen`, and the intro lines `You will need`, `What you need`, `Wat heb je nodig`, `Je hebt nodig`, which count only before the steps heading) and steps (`Bereiding`, `Bereidingswijze`, `Werkwijze`, `Instructies`, `Instructions`, `Method`, `Directions`, `Steps`, `Stappen`, `Bereiden`, `Preparation`). Markdown marks (`#`, `**`) and a closing colon are ignored. In the ingredients, a line that ends in a colon or starts with `#` is a section ("Voor de saus:"). With headings, the first line before them is the name, unless it is the yield line or, without an ingredients heading, an amount line (a yield line leaves the name to the next line, and a text that begins at the first ingredient has no name; a closing colon is dropped from the name, so a first line `Saus:` is the name; a name that holds a yield, "Lasagne voor 6 personen", sets the yield too), and the other lines before them are the description. A text with only a steps heading reads the lines before it as ingredients from the first one that starts with an amount on (`zout en peper` after `1 ui` is an ingredient), and a section line right before that first amount line (`Saus:`) is the section of the lines after it; a text with only an ingredients heading reads the first numbered line (`1. Kook`) or sentence (three words or more, no amount at its start, ending in "." or "!") after the list as a step, and every line after it too. A sentence ends the list only when no later line starts with an amount and is not a sentence itself (an amount line that ends in "." or "!" and has three words or more, "30 minuten laten rusten."), so "Zout en peper naar smaak." between ingredients stays an ingredient. A short line (at most five words) with a number right next to a word such as "personen", "porties" or "serves" sets the yield ("4 personen", "Serves 4"; a range such as "4-6 personen" or "4 tot 6 personen" gives the lower number); a longer line such as "500 g pasta (voor 4 personen)" stays an ingredient. Among the ingredients, a line is the yield only when it holds nothing but numbers, such words and a filler such as "voor" ("Voor 4 personen"), so "1 portie rijst" stays an ingredient. Step numbers ("1.", "Stap 2:", "Step 3") are removed.

Without headings the split is a guess: the first line is the name when it does not start with an amount and is not a yield line (otherwise the text has no name, and a yield line leaves the name to the next line; a closing colon is dropped, and a name that holds a yield sets it too), then a line that starts with a digit or a fraction is an ingredient and any other line is a step. A line that holds only a yield ("2 personen") sets the yield, as among the ingredients; a second yield line is left out and the first value stays. A text with no ingredient and no step gives an error and nothing opens.

### One ingredient line

`IngredientLineParser` turns a line into an amount, a unit, an ingredient and a note:

| Source line | Draft line |
|---|---|
| `1 1/2 cups plain flour` | 180 g plain flour (120 g a cup) |
| `2 cups milk` | 475 ml milk (a cup of a liquid is 235 ml, rounded) |
| `1 stick butter` | 115 g butter (113 g, rounded as the editor rounds) |
| `½ tsp salt`, `1½ el olijfolie` | 0.5 teaspoon, 1.5 tablespoon |
| `2-3 el olijfolie` | 2 tablespoons: a range takes its lower number |
| `2 eieren (groot), losgeklopt` | 2 eggs, note "groot, losgeklopt" |
| `een snufje zout` | a pinch of salt |
| `200 g`, `0 g bloem` | no ingredient or no valid amount: kept whole as the name and marked "to check" |

- Amounts: a whole number, a decimal with a point or a comma, a fraction (`1/2`, `1 1/2`, `½`), or a range with a dash or one of "to", "tot", "or", "of", "à", "á" and "a" (`2-3`, `2 to 3 cups`: the lower number is used). A second amount after a slash is skipped (`250g/9oz plain flour` is 250 g plain flour). A name that starts with more of an amount (`2 x 400 g tomaten`, `½ cup + 2 tbsp sugar`, `4oz potatoes`), with a stray mark (`/`, `.`, `)`, a dash) or with a one-letter word (`c. sugar`, `T butter`: a unit this parser does not know) is kept whole and marked "to check". A comma or a point followed by exactly three digits (`1,000 g`, `1.500 ml`) is read as neither a thousand nor a decimal: the line is kept whole and marked "to check". `0,125` is a decimal. Without an amount, "een", "a" and "an" before the exact name of a catalogue ingredient are the amount 1 (`een ui`, `an egg`); before anything else (`een beetje zout`, `a few sprigs of thyme`) they stay in the name and the line has no amount.
- Units, in Dutch and English: g, kg, ml, cl, dl, l, el/tbsp (also written e.l.), tl/tsp (t.l.), stuk(s)/piece, snufje/pinch, and the US units cup, oz, fl oz, lb and stick. cl and dl become millilitres; kg and l keep their unit.
- The ingredient is matched to the catalogue by its exact normalized name in either language, singular or plural. No match gives a new ingredient with the typed name (the editor's "+ New ingredient"). Fuzzy matching is not done: a wrong silent match is worse than a new name the author can see.
- A line the parser cannot read stays whole as the name, and is marked "to check".
- A US amount becomes metric with the NIST Handbook 44 factors (1 lb = 453.59237 g, 1 fl oz = 29.5735295625 ml, 1 cup = 8 fl oz), rounded as the editor scales amounts. A cup of a solid ingredient (flour, butter, honey) needs its weight, so it uses the catalogue's grams per cup and falls back to ml for an ingredient without one, such as a liquid. A stick of butter counts only when the line is about butter.
- A temperature in a step ("350°F", "350 °F", "350 degrees F", and "350F" for a number from 200 up) becomes °C rounded to the nearest 5, so "Bake at 350°F" reads "Bake at 175 °C". A range with one marker ("350-375°F", "350 to 375 degrees F") converts both numbers ("175-190 °C"); a range whose ends round to the same 5 is rounded to whole degrees ("75-80°F" is "24-27 °C"). Two numbers are a range when the larger is at most twice the smaller ("75-80°F", "350-375°F", "from 425 to 350°F"), and a range also reads "and", "en", "or", "of", "to" and "tot" between its numbers ("350 and 375°F"), so "Step 2 - 350°F" converts only the 350. A minus before a number after a space or a bracket is its sign ("-4°F" is "-20 °C").
- A bullet is `-`, `–`, `—`, `*`, `•`, `▪`, `●`, `·` or a checkbox (`☐`, `☑`, `☒`, `▢`, `□`) and is removed from a list line. A line that holds only a bullet or only a step number (`1.`, `Stap 3:`) is left out of the ingredients and the steps. Without headings, a line that starts with a step number and then text (`1. Meng`, `2) Bak`, `Stap 3: Serveer`) is a step; `1.5 dl melk` is still an ingredient.

### Save limits

`ImportDraftBuilder` keeps the draft inside `RecipeRules`: at most 100 ingredient lines and 50 steps, a step of at most 2,000 characters, a note of 200, a new name of 80, a section of 60. What does not fit is cut, and the summary says so. The yield is 4 when the source gives none, and "ready in" is taken only when it is between 1 and 10,080 minutes.

## Grams per cup

`Ingredient.GramsPerCup` is a nullable `int` on the catalogue. The migration `AddGramsPerCup` adds the column (additive, nullable) and fills it from `src/RSipe.DAL/Seed/20261210-grams-per-cup.csv` through `GramsPerCupSeed`: one row per ingredient with its English name, the grams, and the source. The values come from King Arthur Baking's [Ingredient Weight Chart](https://www.kingarthurbaking.com/learn/ingredient-weight-chart); a value that the chart gives per half cup, tablespoon or quarter cup is scaled to a cup. Ingredients that the chart does not hold, or holds twice with different values, are left out and keep no value. The file never changes once the migration uses it: `GramsPerCupSeedTests` pins its SHA-256, checks that it parses, that every name is in the seed list and that each row has a source, and that the migrated database holds exactly these values.

`GET /api/v1/ingredients/grams-per-cup` returns `[{"ingredientId": 7, "grams": 120}]` for the catalogue ingredients that have a value (`RecipeOrchestrator.ListGramsPerCupAsync`). It is a call of its own, so the import does not change `GET /api/v1/ingredients` or its `IngredientName` shape.

The editor shows no grams-per-cup field. The value is a catalogue fact that only the import uses.

## Files

- `src/RSipe.Lib/Import/` (`IngredientLineParser`, `ParsedLine`, `LineScan`, `UnitWords`, `UsUnits`, `UsUnit`, `TemperatureText`, `RecipeTextParser`, `ImportDraftBuilder`, `ImportDraft`, `ImportDraftLine`, `ImportReport`, `GramsPerCup`)
- `src/RSipe.DAL/Entities/Ingredient.cs`, `src/RSipe.DAL/Seed/20261210-grams-per-cup.csv`, `src/RSipe.DAL/Seed/GramsPerCupSeed.cs`, `src/RSipe.DAL/Seed/GramsPerCupSeedRow.cs`, `src/RSipe.DAL/Migrations/20261210081304_AddGramsPerCup.cs`
- `tests/RSipe.Lib.Tests/Import/`, `tests/RSipe.App.Tests/GramsPerCupSeedTests.cs`
