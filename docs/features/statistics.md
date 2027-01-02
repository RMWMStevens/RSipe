# Statistics

A member sees what their household saved by cooking with offers, how often it cooks, and which recipes it comes back to. Roel's decisions: [Cooking statistics](../decisions/20261223-cooking-statistics.md).

## What the member sees

- **The way in:** a round icon button on a phone and a button with the word "Statistics" ("Statistieken") on a wide screen, at the right end of the top row of [On offer this week](offers.md#the-page), on the store tiles too. No other screen links to the page (`/statistics`), and Back returns to the offers page.
- **Who counts:** the accepted members of the member's default group, the member included: "Everyone in Home, 3 people". Without a default group, or alone in it: "Only you".
- **A meal** is one recipe on one day, once, however many ate it.
- **Saved with offers:** whole euros per calendar month for the last 12 months, the running month large with "About". Above zero and under one euro reads "Less than €1", in a column "<1". The line "An estimate." stays in sight, with an (i) beside it that opens why it is an estimate, over the button "Offers from PrijsProfeet". No price, product, store or percentage.
- **Meals cooked:** tabs "Week" and "Month" ("Month" open), the last 12 weeks from Monday or the last 12 months, oldest first, the running one included.
- **Most cooked:** at most 5 recipes over those 12 months; a tie goes to the one cooked last. **Your best rated:** at most 5 by the member's own "Would make again" stars; a tie goes to the most cooked, then the newest rating. A recipe the member may not see (a groupmate's draft) counts in the numbers and is not listed. A row opens the recipe (`?from=statistics`), and Back returns here.
- **Instead of the numbers:** a text for no meals yet; for no meals with "Remember what I ate" off (button to Food rules); for no supermarkets picked and nothing saved (button to the offers page); for no connection and a failed load. Best rated shows without meals too.
- While `Offers:Enabled` is off, nothing is worked out and "Saved with offers" is away. The page's one way in is then away with the offers page.

Each column has its number and period as text; the bar is hidden from screen readers. Where 12 columns don't fit (a small phone with large text), the chart is a line per period without bars.

## The amount saved

The amount is worked out once, when "Cooked" is saved ([Cooked meals](cooked-meals.md)), because the offers are gone later.

```mermaid
sequenceDiagram
    participant App as Client
    participant Cooked as CookedOrchestrator
    participant Savings as OfferSavings
    participant Snapshot as OfferSnapshot (offers.json)
    participant DB as SQLite
    App->>Cooked: PUT cooked (day, people)
    Cooked->>Savings: cents off for this recipe
    Savings->>DB: stores of everyone ticked, shopping days
    Savings->>Snapshot: offers, past ones included
    Savings-->>Cooked: cents (0 without an offer)
    Cooked->>DB: rows with SavedCents
```

- The sum is the offers page's ([matching and prices](offers.md#matching-and-prices-r7-r8-r9-r13)), over the supermarkets of the saver and the people ticked, together.
- The offers that count ran on the last shopping day on or before the cooked day; without shopping days, on the cooked day. The shopping days are those of the saver's default group, else the saver's own.
- The offers file keeps offers that ended or left the source for 15 days (`OfferHistory`): up to 6 days back to mark a meal, 1 for time zones and at most 6 back to the shopping day is 13 days, so 2 to spare. They never show as an offer.
- Every row the save adds holds the whole amount (`CookedMeals.SavedCents`). A meal counts once; when its rows differ, the highest counts.
- A failure never stops the save: the amount is then 0, and the log holds the error's type only.
- Undo, the switch off, leaving and the 12-month sweep remove the amounts with the rows.

## The call

`GET /api/v1/statistics?today=2026-12-24`, for signed-in members. `today` is the device's day; it must lie within a day of the server's UTC day, or the answer is 400. The answer (`CookingStatistics`) holds the group's name and size, the two switches of the empty states, three series of 12 and the two recipe lists. It never says who ate, on which day, or a number per person.

## Files

- Data: `src/RSipe.DAL/Entities/CookedMeal.cs`, `src/RSipe.DAL/Migrations/20261225005928_AddCookedMealSavedCents.cs`
- Server: `src/RSipe.App/Statistics/`, `src/RSipe.App/Offers/OfferSavings.cs`, `OffersOrchestrator.cs`, `OfferSnapshot.cs`, `src/RSipe.App/Recipes/CookedOrchestrator.cs`, `RecipeOrchestrator.List.cs`, `src/RSipe.App/Hosting/AmsterdamTime.cs`
- Shared: `src/RSipe.Lib/Statistics/CookingStatistics.cs`, `StatisticsPeriods.cs`, `src/RSipe.Lib/Offers/OfferHistory.cs`, `OfferModels.cs`, `src/RSipe.Lib/Week/WeekFresh.cs`, `src/RSipe.Lib/Text/MainNavigation.cs`
- Client: `src/RSipe.Client/Pages/StatisticsPage.razor`, `OffersPage.razor` (the button), `src/RSipe.Client/Components/StatColumns.razor`, `DayPhoto.razor`, `StatisticsText.cs`, `RecipeTopRow.razor` (Back), `src/RSipe.Client/Services/StatisticsApi.cs`, `src/RSipe.Client/Resources/StatisticsStrings.cs`, `.resx` and `.nl.resx`, `src/RSipe.Client/wwwroot/css/statistics.css`, `wide-layout.css`
- `?from=statistics`: `src/RSipe.Client/Pages/RecipePage.State.cs`, `CookingPage.razor`, `ContributedVariationPage.razor`
- Registration and focus: `src/RSipe.App/Program.cs`, `src/RSipe.Client/Program.cs`, `src/RSipe.Client/Layout/FocusAfterStart.razor`
- Tests: named `Statistics*`, `Offer*` and `Cooked*` in `tests/`
