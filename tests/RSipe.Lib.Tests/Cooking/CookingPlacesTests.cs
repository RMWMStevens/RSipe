using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingPlacesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static CookingPlace Place(int recipeId, int version = 1, DateTimeOffset? savedAt = null, CookingScreen? screen = null) =>
        new(recipeId, version, savedAt ?? Noon, 4, screen ?? CookingScreen.Ingredients, []);

    [Fact]
    public void Find_SameRecipeAndVersion_GivesThePlace()
    {
        var places = new CookingPlaces([Place(7, version: 3)]);

        Assert.Equal(7, places.Find(7, 3, Noon)?.RecipeId);
    }

    [Fact]
    public void Find_OtherRecipeOrOtherVersion_GivesNothing()
    {
        var places = new CookingPlaces([Place(7, version: 3)]);

        Assert.Null(places.Find(8, 3, Noon));
        Assert.Null(places.Find(7, 4, Noon));
    }

    [Fact]
    public void Find_After24HoursWithoutAChange_GivesNothing()
    {
        var places = new CookingPlaces([Place(7)]);

        Assert.NotNull(places.Find(7, 1, Noon.AddHours(24)));
        Assert.Null(places.Find(7, 1, Noon.AddHours(24).AddSeconds(1)));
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
            places.Save(Place(id));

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
    public void Clear_DropsEveryPlace()
    {
        var places = new CookingPlaces([Place(1), Place(2)]);

        places.Clear();

        Assert.Empty(places.Places);
    }
}
