using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingPlacesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static CookingPlace Place(int recipeId, int version = 1, DateTimeOffset? savedAt = null, CookingScreen? screen = null) =>
        new(recipeId, version, savedAt ?? Noon, 4, screen ?? CookingScreen.Ingredients, [], 0);

    [Fact]
    public void Rename_ThePlaceGoesOnUnderTheNewIdAndVersion()
    {
        var places = new CookingPlaces([Place(-1, version: 0)]);

        Assert.True(places.Rename(-1, 41, 1));

        Assert.Equal(41, places.Find(41, 1, Noon, 0)?.RecipeId);
        Assert.False(places.Rename(-1, 42, 1));
    }

    [Fact]
    public void Find_SameRecipeAndVersion_GivesThePlace()
    {
        var places = new CookingPlaces([Place(7, version: 3)]);

        Assert.Equal(7, places.Find(7, 3, Noon, 0)?.RecipeId);
    }

    [Fact]
    public void Find_OtherRecipeOrOtherVersion_GivesNothing()
    {
        var places = new CookingPlaces([Place(7, version: 3)]);

        Assert.Null(places.Find(8, 3, Noon, 0));
        Assert.Null(places.Find(7, 4, Noon, 0));
    }

    [Fact]
    public void Find_PlaceOfAnotherVariation_GivesNothing()
    {
        var places = new CookingPlaces([Place(7, version: 3) with { Variation = 2 }]);

        Assert.Null(places.Find(7, 3, Noon, 0));
        Assert.Null(places.Find(7, 3, Noon, variation: 1));
        Assert.Equal(2, places.Find(7, 3, Noon, variation: 2)?.Variation);
    }

    [Fact]
    public void Begin_InAnotherVariation_StartsAtTheIngredientsAndReplacesTheRecipesPlace()
    {
        var kept = Place(7, version: 3, screen: CookingScreen.ForStep(4)) with { Ticked = [1, 2] };
        var places = new CookingPlaces([kept]);

        var vegan = places.Begin(7, 3, 6, Noon, variation: 1);
        var again = places.Begin(7, 3, 8, Noon, variation: 1);

        Assert.Equal(CookingScreen.Ingredients, vegan.Screen);
        Assert.Empty(vegan.Ticked);
        Assert.Equal(1, Assert.Single(places.Places).Variation);
        Assert.Equal(8, again.Servings);
    }

    [Fact]
    public void Find_After24HoursWithoutAChange_GivesNothing()
    {
        var places = new CookingPlaces([Place(7)]);

        Assert.NotNull(places.Find(7, 1, Noon.AddHours(24), 0));
        Assert.Null(places.Find(7, 1, Noon.AddHours(24).AddSeconds(1), 0));
    }

    [Fact]
    public void Save_ReplacesTheRecipesPlaceAndPutsItFirst()
    {
        var places = new CookingPlaces([Place(1), Place(2)]);

        places.Save(Place(2, screen: CookingScreen.ForStep(3)));

        Assert.Equal([2, 1], places.Places.Select(place => place.RecipeId));
        Assert.Equal(CookingScreen.ForStep(3), places.Places[0].Screen);
    }

    [Fact]
    public void Save_KeepsAtMostTenRecipes_AndDropsTheOldest()
    {
        var places = new CookingPlaces([]);

        for (var id = 1; id <= CookingPlaces.Max + 2; id++)
        {
            places.Save(Place(id));
        }

        Assert.Equal(CookingPlaces.Max, places.Places.Count);
        Assert.Equal(CookingPlaces.Max + 2, places.Places[0].RecipeId);
        Assert.DoesNotContain(places.Places, place => place.RecipeId is 1 or 2);
    }

    [Fact]
    public void Remove_DropsOnlyThatRecipe()
    {
        var places = new CookingPlaces([Place(1), Place(2)]);

        places.Remove(1);

        Assert.Equal(2, Assert.Single(places.Places).RecipeId);
    }

    [Fact]
    public void Begin_WithAKeptPlace_KeepsTheScreenAndTicksAndTakesTheNewServings()
    {
        var kept = new CookingPlace(7, 3, Noon.AddHours(-2), 4, CookingScreen.ForStep(2), [0, 3], 0);
        var places = new CookingPlaces([kept]);

        var place = places.Begin(7, 3, 6, Noon, 0);

        Assert.Equal(6, place.Servings);
        Assert.Equal(Noon, place.SavedAt);
        Assert.Equal(CookingScreen.ForStep(2), place.Screen);
        Assert.Equal([0, 3], place.Ticked);
        Assert.Same(place, Assert.Single(places.Places));
    }

    [Fact]
    public void Begin_WithoutAKeptPlace_StartsOnTheIngredientsWithNoTicks()
    {
        var places = new CookingPlaces([Place(7, version: 2, screen: CookingScreen.ForStep(2))]);

        var place = places.Begin(7, 3, 6, Noon, 0);

        Assert.Equal(3, place.Version);
        Assert.Equal(6, place.Servings);
        Assert.Equal(CookingScreen.Ingredients, place.Screen);
        Assert.Empty(place.Ticked);
        Assert.Same(place, Assert.Single(places.Places));
    }

    [Fact]
    public void Begin_AKeptPlaceOver24HoursOld_StartsAgain()
    {
        var places = new CookingPlaces([new CookingPlace(7, 3, Noon.AddHours(-25), 4, CookingScreen.ForStep(2), [1], 0)]);

        var place = places.Begin(7, 3, 4, Noon, 0);

        Assert.Equal(CookingScreen.Ingredients, place.Screen);
        Assert.Empty(place.Ticked);
    }
}
