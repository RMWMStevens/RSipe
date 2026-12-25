using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeLocalSearchTests
{
    private static RecipeSummary Recipe(int id, string name, RecipeTypes types = RecipeTypes.Dinner, int? readyIn = null, bool mine = false) =>
        new(id, name, types, readyIn, "Cook", false, mine);

    private static RecipeQuery Query(
        string text = "", bool mine = false, int? cook = null, RecipeTypes types = RecipeTypes.None, int? readyMax = null,
        int? readyMin = null, int[]? with = null, int[]? without = null, bool fits = false) =>
        new(text, mine, cook, types, readyMax, with ?? [], without ?? [], fits, readyMin);

    private static int[] Ids(IEnumerable<RecipeSummary> recipes) => [.. recipes.Select(recipe => recipe.Id)];

    private static readonly RecipeSummary[] Recipes =
    [
        Recipe(1, "Kippensoep", RecipeTypes.Dinner, readyIn: 30, mine: true),
        Recipe(2, "Curry met kip", RecipeTypes.Lunch | RecipeTypes.Dinner, readyIn: 45),
        Recipe(3, "Crème brûlée", RecipeTypes.Dessert, readyIn: 20, mine: true),
        Recipe(4, "Pannenkoeken", RecipeTypes.Breakfast),
    ];

    [Fact]
    public void NameMatches_HoldEveryWord_InAnyOrder()
    {
        Assert.Equal([2], Ids(RecipeLocalSearch.NameMatches(Recipes, Query("kip curry"))));
        Assert.Equal([2], Ids(RecipeLocalSearch.NameMatches(Recipes, Query("met curry"))));
        Assert.Equal([1, 2], Ids(RecipeLocalSearch.NameMatches(Recipes, Query("kip"))));
    }

    [Fact]
    public void NameMatches_IgnoreAccentsAndCase()
    {
        Assert.Equal([3], Ids(RecipeLocalSearch.NameMatches(Recipes, Query("CREME brulee"))));
    }

    [Fact]
    public void NameMatches_AlsoHoldTheTranslatedName()
    {
        RecipeSummary[] list = [.. Recipes, Recipe(5, "Chicken satay") with { Language = "en", TranslatedName = "Kippensaté" }];

        Assert.Equal([5], Ids(RecipeLocalSearch.NameMatches(list, Query("kippensate"))));
        Assert.Equal([1, 5], Ids(RecipeLocalSearch.NameMatches(list, Query("kippen"))));
        Assert.Equal([5], Ids(RecipeLocalSearch.Offline(list, Query("satay"))));
    }

    [Fact]
    public void NameMatches_AreNone_UnderTheTwoLetterRule()
    {
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query("k")));
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query(" , ")));
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query()));
    }

    [Fact]
    public void NameMatches_AreNone_WithAnyFilterOn()
    {
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query("kip", types: RecipeTypes.Dinner)));
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query("kip", mine: true)));
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query("kip", readyMax: 60)));
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query("kip", with: [5])));
        Assert.Empty(RecipeLocalSearch.NameMatches(Recipes, Query("kip", fits: true)));
    }

    [Fact]
    public void Offline_WithNoTextAndNoFilter_IsTheWholeList()
    {
        Assert.Equal([1, 2, 3, 4], Ids(RecipeLocalSearch.Offline(Recipes, Query())));
    }

    [Fact]
    public void Offline_MatchesNames_AndNarrowsByType()
    {
        Assert.Equal([1, 2], Ids(RecipeLocalSearch.Offline(Recipes, Query("kip"))));
        Assert.Equal([2], Ids(RecipeLocalSearch.Offline(Recipes, Query("kip", types: RecipeTypes.Lunch))));
        Assert.Equal([1, 2, 4], Ids(RecipeLocalSearch.Offline(Recipes, Query(types: RecipeTypes.Dinner | RecipeTypes.Breakfast))));
    }

    [Fact]
    public void Offline_ReadyLimit_DropsARecipeWithoutATime()
    {
        Assert.Equal([1, 2, 3], Ids(RecipeLocalSearch.Offline(Recipes, Query(readyMax: 60))));
        Assert.Equal([1, 3], Ids(RecipeLocalSearch.Offline(Recipes, Query(readyMax: 30))));
        Assert.Equal([1, 2], Ids(RecipeLocalSearch.Offline(Recipes, Query(readyMin: 30))));
        Assert.Equal([1], Ids(RecipeLocalSearch.Offline(Recipes, Query(readyMin: 30, readyMax: 30))));
    }

    [Fact]
    public void Offline_FiltersItCannotCheck_ChangeNothing()
    {
        var plain = Ids(RecipeLocalSearch.Offline(Recipes, Query("kip")));

        Assert.Equal(plain, Ids(RecipeLocalSearch.Offline(Recipes, Query("kip", cook: 7))));
        Assert.Equal(plain, Ids(RecipeLocalSearch.Offline(Recipes, Query("kip", with: [5]))));
        Assert.Equal(plain, Ids(RecipeLocalSearch.Offline(Recipes, Query("kip", without: [5]))));
        Assert.Equal(plain, Ids(RecipeLocalSearch.Offline(Recipes, Query("kip", fits: true))));
    }

    [Theory]
    [InlineData(RecipeStatus.Draft, new[] { 2 })]
    [InlineData(RecipeStatus.Published, new[] { 1 })]
    public void Offline_Status_KeepsDraftsOrPublishedOnes(RecipeStatus status, int[] expected)
    {
        RecipeSummary[] recipes = [Recipe(1, "Kippensoep"), Recipe(2, "Kip concept", mine: true) with { IsDraft = true }];
        var query = Query("kip") with { Status = status };

        Assert.Equal(expected, Ids(RecipeLocalSearch.Offline(recipes, query)));
        Assert.False(RecipeLocalSearch.HasUncheckedFilters(query));
        Assert.Empty(RecipeLocalSearch.NameMatches(recipes, query));
    }

    [Fact]
    public void Offline_Seasons_MatchesAnyOfThePicked_AndNoRecipeWithout()
    {
        RecipeSummary[] recipes =
        [
            Recipe(1, "Tart") with { Seasons = RecipeSeasons.Summer },
            Recipe(2, "Stamppot") with { Seasons = RecipeSeasons.Winter | RecipeSeasons.Christmas },
            Recipe(3, "Pasta"),
        ];

        Assert.Equal([1], Ids(RecipeLocalSearch.Offline(recipes, Query() with { Seasons = RecipeSeasons.Summer })));
        Assert.Equal([1, 2], Ids(RecipeLocalSearch.Offline(recipes, Query() with { Seasons = RecipeSeasons.Summer | RecipeSeasons.Christmas })));
        Assert.False(RecipeLocalSearch.HasUncheckedFilters(Query() with { Seasons = RecipeSeasons.Summer }));
        Assert.Empty(RecipeLocalSearch.NameMatches(recipes, Query("tart") with { Seasons = RecipeSeasons.Summer }));
    }

    [Fact]
    public void OnDeviceOnly_ADraftFilterOrASearch_KeepsTheMatches()
    {
        RecipeSummary[] recipes = [Recipe(-1, "Kip concept", mine: true) with { IsDraft = true }];

        Assert.Equal([-1], Ids(RecipeLocalSearch.OnDeviceOnly(recipes, Query(), searchFailed: false)));
        Assert.Equal([-1], Ids(RecipeLocalSearch.OnDeviceOnly(recipes, Query() with { Status = RecipeStatus.Draft }, searchFailed: false)));
        Assert.Equal([-1], Ids(RecipeLocalSearch.OnDeviceOnly(recipes, Query("kip"), searchFailed: false)));
        Assert.Empty(RecipeLocalSearch.OnDeviceOnly(recipes, Query("soep"), searchFailed: false));
        Assert.Empty(RecipeLocalSearch.OnDeviceOnly(recipes, Query() with { Status = RecipeStatus.Published }, searchFailed: false));
    }

    [Fact]
    public void OnDeviceOnly_AFilterItCannotCheck_LeavesThemOutUntilTheSearchFails()
    {
        foreach (var query in new[]
        {
            Query(with: [1]), Query(without: [1]), Query(fits: true),
            Query() with { Diet = DietLevel.Vegan }, Query() with { WithoutAllergens = Allergens.Milk },
            Query() with { LastCooked = LastCooked.Never },
        })
        {
            Assert.Empty(RecipeLocalSearch.OnDeviceOnly(Recipes, query, searchFailed: false));
            Assert.Equal([1, 2, 3, 4], Ids(RecipeLocalSearch.OnDeviceOnly(Recipes, query, searchFailed: true)));
        }
    }

    [Fact]
    public void HasUncheckedFilters_NamesOneCook_MustHave_LeaveOut_Fits_Diet_AndAllergens()
    {
        Assert.True(RecipeLocalSearch.HasUncheckedFilters(Query() with { Diet = DietLevel.Vegetarian }));
        Assert.True(RecipeLocalSearch.HasUncheckedFilters(Query() with { WithoutAllergens = Allergens.Gluten }));
        Assert.False(RecipeLocalSearch.HasUncheckedFilters(Query("kip", types: RecipeTypes.Dinner, readyMax: 30)));
        Assert.True(RecipeLocalSearch.HasUncheckedFilters(Query(cook: 7)));
        Assert.True(RecipeLocalSearch.HasUncheckedFilters(Query(with: [1])));
        Assert.True(RecipeLocalSearch.HasUncheckedFilters(Query(without: [1])));
        Assert.True(RecipeLocalSearch.HasUncheckedFilters(Query(fits: true)));
    }

    [Fact]
    public void Offline_SpiceAtMost_MatchesTheLevelAndLower_AndDropsRecipesWithoutOne()
    {
        RecipeSummary[] recipes =
        [
            new(1, "Not spicy", RecipeTypes.Dinner, null, "Cook", false, false, Spice: RecipeSpice.NotSpicy),
            new(2, "Mild", RecipeTypes.Dinner, null, "Cook", false, false, Spice: RecipeSpice.Mild),
            new(3, "Hot", RecipeTypes.Dinner, null, "Cook", false, false, Spice: RecipeSpice.Hot),
            new(4, "No level", RecipeTypes.Dinner, null, "Cook", false, false),
        ];

        Assert.Equal([1], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { SpiceMax = RecipeSpice.NotSpicy })));
        Assert.Equal([1, 2], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { SpiceMax = RecipeSpice.Mild })));
        Assert.Equal([1, 2, 3], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { SpiceMax = RecipeSpice.Hot })));
    }

    [Fact]
    public void Offline_Style_MatchesThePickedStyle_AndDropsRecipesWithoutOne()
    {
        RecipeSummary[] recipes =
        [
            new(1, "Easy", RecipeTypes.Dinner, null, "Cook", false, false, Style: RecipeStyle.Easy),
            new(2, "Fancy", RecipeTypes.Dinner, null, "Cook", false, false, Style: RecipeStyle.Fancy),
            new(3, "No style", RecipeTypes.Dinner, null, "Cook", false, false),
        ];

        Assert.Equal([1], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { Style = RecipeStyle.Easy })));
        Assert.Equal([2], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { Style = RecipeStyle.Fancy })));
    }

    [Fact]
    public void Offline_Rating_MatchesTheAverage_AndDropsUnratedRecipes()
    {
        RecipeSummary[] recipes =
        [
            new(1, "Low", RecipeTypes.Dinner, null, "Cook", false, false, RatingAverage: 2.9),
            new(2, "Three", RecipeTypes.Dinner, null, "Cook", false, false, RatingAverage: 3.0),
            new(3, "Four", RecipeTypes.Dinner, null, "Cook", false, false, RatingAverage: 4.2),
            new(4, "Unrated", RecipeTypes.Dinner, null, "Cook", false, false),
        ];

        Assert.Equal([2, 3], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { RatingMin = 3 })));
        Assert.Equal([3], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { RatingMin = 4 })));
    }

    [Fact]
    public void Offline_Source_MatchesAnyPickedSource()
    {
        RecipeSummary[] recipes =
        [
            new(1, "Own", RecipeTypes.Dinner, null, "Cook", false, false, SourceKind: SourceKind.Own),
            new(2, "Website", RecipeTypes.Dinner, null, "Cook", false, false, SourceKind: SourceKind.Website),
            new(3, "Product", RecipeTypes.Dinner, null, "Cook", false, false, SourceKind: SourceKind.Product),
        ];

        Assert.Equal([1], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { Sources = [SourceKind.Own] })));
        Assert.Equal([2, 3], Ids(RecipeLocalSearch.Offline(recipes, RecipeQuery.Empty with { Sources = [SourceKind.Website, SourceKind.Product] })));
    }

    [Fact]
    public void HasUncheckedFilters_TheNewFiltersAreCheckedOnTheDevice()
    {
        Assert.False(RecipeLocalSearch.HasUncheckedFilters(RecipeQuery.Empty with
        {
            SpiceMax = RecipeSpice.Medium,
            Style = RecipeStyle.Easy,
            RatingMin = 3,
            Sources = [SourceKind.Own],
        }));
    }
}
