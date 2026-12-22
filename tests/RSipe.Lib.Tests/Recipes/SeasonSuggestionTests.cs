using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class SeasonSuggestionTests
{
    private static IngredientName Ingredient(int id, string? nameEn) => new(id, null, null, nameEn, null);

    private static readonly IngredientName Strawberries = Ingredient(1, "Strawberries");
    private static readonly IngredientName Cherries = Ingredient(2, "cherries");
    private static readonly IngredientName Kale = Ingredient(3, "kale");
    private static readonly IngredientName Pumpkin = Ingredient(4, "pumpkin");
    private static readonly IngredientName Flour = Ingredient(5, "flour");

    [Fact]
    public void Of_IngredientsOfOneSeason_GivesThatSeason_AndEachOfThemOnce()
    {
        var (season, from) = SeasonSuggestion.Of([Flour, Strawberries, null, Cherries, Strawberries]);

        Assert.Equal(RecipeSeasons.Summer, season);
        Assert.Equal([Strawberries, Cherries], from);
    }

    [Fact]
    public void Of_IngredientsOfTwoSeasons_GivesNone()
    {
        var (season, from) = SeasonSuggestion.Of([Kale, Pumpkin]);

        Assert.Equal(RecipeSeasons.None, season);
        Assert.Empty(from);
    }

    [Fact]
    public void Of_NoListedIngredient_GivesNone()
    {
        var (season, from) = SeasonSuggestion.Of([Flour, Ingredient(6, null), null]);

        Assert.Equal(RecipeSeasons.None, season);
        Assert.Empty(from);
    }
}
