using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeSorterTests
{
    private static readonly DateTime Day = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private static RecipeSummary Recipe(
        int id, string name, int minutesOld = 0, int? readyIn = null, int views = 0, int? openedMinutesAgo = null) =>
        new(id, name, RecipeTypes.Dinner, readyIn, "Cook", false, false,
            ListedAt: Day.AddMinutes(-minutesOld), Views: views, LastOpenedAt: openedMinutesAgo is { } ago ? Day.AddMinutes(-ago) : null);

    private static int[] Ids(IEnumerable<RecipeSummary> recipes) => [.. recipes.Select(recipe => recipe.Id)];

    [Fact]
    public void Order_WithSearchWords_PutsARecipeWhoseTranslatedNameHoldsTheWordFirst()
    {
        RecipeSummary[] recipes =
        [
            Recipe(1, "Rice pudding", minutesOld: 5),
            Recipe(2, "Chicken satay", minutesOld: 30) with { Language = "en", TranslatedName = "Kippensaté" },
        ];

        Assert.Equal([2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Newest, ["kippensate"])));
    }

    [Fact]
    public void Newest_IsNewestFirst_AndATieGoesToTheHigherId()
    {
        RecipeSummary[] recipes = [Recipe(1, "A", minutesOld: 30), Recipe(2, "B", minutesOld: 10), Recipe(3, "C", minutesOld: 20), Recipe(4, "D", minutesOld: 10)];

        Assert.Equal([4, 2, 3, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Newest)));
    }

    [Fact]
    public void Oldest_IsTheReverseOfNewest()
    {
        RecipeSummary[] recipes = [Recipe(1, "A", minutesOld: 30), Recipe(2, "B", minutesOld: 10), Recipe(3, "C", minutesOld: 20), Recipe(4, "D", minutesOld: 10)];

        Assert.Equal(Ids(RecipeSorter.Order(recipes, RecipeSortBy.Newest)).Reverse(), Ids(RecipeSorter.Order(recipes, RecipeSortBy.Oldest)));
    }

    [Fact]
    public void Popular_MostViewsFirst_NoViewsLast_TiesNewestFirst()
    {
        RecipeSummary[] recipes = [Recipe(1, "A", minutesOld: 10), Recipe(2, "B", minutesOld: 20, views: 3), Recipe(3, "C", minutesOld: 30, views: 7), Recipe(4, "D", minutesOld: 40, views: 3), Recipe(5, "E", minutesOld: 5)];

        Assert.Equal([3, 2, 4, 5, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Popular)));
    }

    [Fact]
    public void Recent_LastOpenedFirst_NeverOpenedAfterThemNewestFirst()
    {
        RecipeSummary[] recipes = [Recipe(1, "A", minutesOld: 10), Recipe(2, "B", minutesOld: 20, openedMinutesAgo: 50), Recipe(3, "C", minutesOld: 30, openedMinutesAgo: 5), Recipe(4, "D", minutesOld: 5)];

        Assert.Equal([3, 2, 4, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Recent)));
    }

    [Fact]
    public void NameAscendingAndDescending_IgnoreCaseAndAccents()
    {
        RecipeSummary[] recipes = [Recipe(1, "pannenkoeken"), Recipe(2, "Crème brûlée"), Recipe(3, "Zuurkool"), Recipe(4, "ananas taart"), Recipe(5, "Éclair")];

        Assert.Equal([4, 2, 5, 1, 3], Ids(RecipeSorter.Order(recipes, RecipeSortBy.NameAscending)));
        Assert.Equal([3, 1, 5, 2, 4], Ids(RecipeSorter.Order(recipes, RecipeSortBy.NameDescending)));
    }

    [Fact]
    public void NameTie_IsNewestFirst()
    {
        RecipeSummary[] recipes = [Recipe(1, "Soup", minutesOld: 30), Recipe(2, "SOUP", minutesOld: 10)];

        Assert.Equal([2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.NameAscending)));
        Assert.Equal([2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.NameDescending)));
    }

    [Fact]
    public void Time_ShortestOrLongestFirst_NoTimeLastInBothDirections_TiesNewestFirst()
    {
        RecipeSummary[] recipes = [Recipe(1, "A", minutesOld: 10), Recipe(2, "B", minutesOld: 20, readyIn: 30), Recipe(3, "C", minutesOld: 30, readyIn: 90), Recipe(4, "D", minutesOld: 5, readyIn: 30), Recipe(5, "E", minutesOld: 2)];

        Assert.Equal([4, 2, 3, 5, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.TimeAscending)));
        Assert.Equal([3, 4, 2, 5, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.TimeDescending)));
    }

    [Fact]
    public void SearchWords_TheNameMatchesComeFirst_AndTheSortOrdersEachGroup()
    {
        // "kip": ids 1 and 3 hold it in the name; 2 and 4 matched through an ingredient.
        RecipeSummary[] recipes = [Recipe(1, "Kip curry", readyIn: 50), Recipe(2, "Rijstschotel", readyIn: 20), Recipe(3, "Kippensoep", readyIn: 30), Recipe(4, "Salade", readyIn: 10)];

        var ordered = RecipeSorter.Order(recipes, RecipeSortBy.TimeAscending, ["kip"]);

        Assert.Equal([3, 1, 4, 2], Ids(ordered));
    }

    [Fact]
    public void SearchWords_EveryWordMustBeInTheName()
    {
        RecipeSummary[] recipes = [Recipe(1, "Kip", minutesOld: 1), Recipe(2, "Kip curry", minutesOld: 2)];

        Assert.Equal([2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Newest, ["kip", "curry"])));
        Assert.Equal([1, 2], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Newest, [])));
    }

    [Fact]
    public void Order_DoesNotChangeTheInput_AndKeepsEveryRecipe()
    {
        RecipeSummary[] recipes = [Recipe(1, "B", minutesOld: 1), Recipe(2, "A", minutesOld: 2)];

        var ordered = RecipeSorter.Order(recipes, RecipeSortBy.NameAscending);

        Assert.Equal([1, 2], Ids(recipes));
        Assert.Equal([2, 1], Ids(ordered));
    }

    [Fact]
    public void BestRated_HighestFirst_ThenMostRatings_ThenNewest_WithoutARatingLast()
    {
        RecipeSummary[] recipes =
        [
            Recipe(1, "A", minutesOld: 10) with { RatingAverage = 4.0, RatingCount = 2 },
            Recipe(2, "B", minutesOld: 20) with { RatingAverage = 4.5, RatingCount = 1 },
            Recipe(3, "C", minutesOld: 30) with { RatingAverage = 4.0, RatingCount = 5 },
            Recipe(4, "D", minutesOld: 5) with { RatingAverage = 4.0, RatingCount = 5 },
            Recipe(5, "E", minutesOld: 1),
        ];

        // 2 (4.5) first; then 4 and 3 (4.0 with 5 ratings, 4 is the newer); then 1 (4.0 with 2); 5 has no rating and comes last.
        Assert.Equal([2, 4, 3, 1, 5], Ids(RecipeSorter.Order(recipes, RecipeSortBy.BestRated)));
    }

    [Fact]
    public void Suggested_FewestDislikesFirst_ThenBestRated_NoRatingCountsAs3_ThenNewest()
    {
        RecipeSummary[] recipes =
        [
            Recipe(1, "A", minutesOld: 10) with { Dislikes = 1, RatingAverage = 5.0 },
            Recipe(2, "B", minutesOld: 20) with { RatingAverage = 4.0 },
            Recipe(3, "C", minutesOld: 30),
            Recipe(4, "D", minutesOld: 5) with { RatingAverage = 3.0 },
            Recipe(5, "E", minutesOld: 2) with { RatingAverage = 4.0 },
        ];

        // The recipes with no dislikes come first: 5 and 2 (4.0, 5 is the newer), then 4 and 3 (3.0, no rating counts as 3, 4 is the newer).
        Assert.Equal([5, 2, 4, 3, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Suggested)));
    }

    // The day "Suggested" counts the last 4 weeks from, and the days the recipes were last eaten.
    private static readonly DateOnly Today = new(2026, 12, 8);

    private static RecipeSummary Eaten(int id, int daysAgo) =>
        Recipe(id, $"R{id}", minutesOld: id) with { LastDayEaten = Today.AddDays(-daysAgo) };

    [Fact]
    public void Suggested_HadInTheLast4Weeks_GoesToTheBottom()
    {
        RecipeSummary[] recipes =
        [
            Eaten(1, 10) with { RatingAverage = 5.0 }, // had it lately, but the best rated
            Eaten(2, 40),
            Recipe(3, "R3", minutesOld: 3), // never had
        ];

        // 3 (never) and 2 (40 days ago) above 1 (10 days ago), whatever the rating.
        Assert.Equal([3, 2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Suggested, today: Today)));
    }

    [Fact]
    public void Suggested_The4WeeksBoundary_AnExacly28DaysOldMealStillCountsAsLately()
    {
        RecipeSummary[] recipes = [Eaten(1, 28), Eaten(2, 29)];

        // 28 days ago is still inside the last 4 weeks, so it goes to the bottom; 29 days ago is not.
        Assert.Equal([2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Suggested, today: Today)));
    }

    [Fact]
    public void Suggested_NotLately_NeverHadFirst_ThenLongestAgo()
    {
        RecipeSummary[] recipes =
        [
            Eaten(1, 40),
            Eaten(2, 100),
            Recipe(3, "R3", minutesOld: 3), // never had
        ];

        // All outside the last 4 weeks and equal otherwise: never had first, then the longest ago.
        Assert.Equal([3, 2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Suggested, today: Today)));
    }

    [Fact]
    public void Suggested_TheCookedKeysComeBeforeTheDislikes()
    {
        RecipeSummary[] recipes =
        [
            Eaten(1, 10) with { Dislikes = 0, RatingAverage = 5.0 }, // lately, no dislikes, best rated
            Eaten(2, 40) with { Dislikes = 3 }, // not lately, but disliked
        ];

        // The 4-week key decides before the dislikes and the rating do.
        Assert.Equal([2, 1], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Suggested, today: Today)));
    }

    [Fact]
    public void Suggested_WithoutAToday_NothingCountsAsLately()
    {
        RecipeSummary[] recipes =
        [
            Eaten(1, 10) with { Dislikes = 0, RatingAverage = 5.0 },
            Eaten(2, 40) with { Dislikes = 3 },
        ];

        // No today (a list without the server's answer): the 4-week key is out, so the dislikes and rating decide as before.
        Assert.Equal([1, 2], Ids(RecipeSorter.Order(recipes, RecipeSortBy.Suggested)));
    }

    [Theory]
    [InlineData(RecipeSortBy.Recent)]
    [InlineData(RecipeSortBy.Newest)]
    [InlineData(RecipeSortBy.Oldest)]
    [InlineData(RecipeSortBy.Popular)]
    [InlineData(RecipeSortBy.NameAscending)]
    [InlineData(RecipeSortBy.NameDescending)]
    [InlineData(RecipeSortBy.TimeAscending)]
    [InlineData(RecipeSortBy.TimeDescending)]
    [InlineData(RecipeSortBy.Suggested)]
    [InlineData(RecipeSortBy.BestRated)]
    public void KeyAndParse_RoundTrip(RecipeSortBy sort)
    {
        Assert.Equal(sort, RecipeSorter.Parse(RecipeSorter.Key(sort), RecipeSortBy.Newest));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("99")]
    [InlineData("newest")]
    public void Parse_NoneOrUnknownText_GivesNewest(string? text)
    {
        Assert.Equal(RecipeSortBy.Newest, RecipeSorter.Parse(text, RecipeSortBy.Newest));
    }
}
