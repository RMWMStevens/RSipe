using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Recipes.NutritionKit;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeNutritionTests
{
    // 200 g flour (700 kcal, 20 g protein, 140 g carbohydrate, 2 g fat) and 2 eggs of 50 g (140 kcal, 12.5, 0.5, 9.5):
    // 840 kcal, 32.5 g protein, 140.5 g carbohydrate, 11.5 g fat in all.
    private static readonly RecipeIngredientLine[] Pancakes = [Line(200m, Unit.Gram, Flour), Line(2m, Unit.Piece, Egg)];

    [Fact]
    public void Of_People_DividesTheSumsByTheYield()
    {
        var nutrition = RecipeNutrition.Of(Pancakes, 4, YieldUnit.People);

        Assert.Equal((210m, 8.125m, 35.125m, 2.875m), (nutrition.Kcal, nutrition.Protein, nutrition.Carbohydrate, nutrition.Fat));
        Assert.Equal(YieldUnit.People, nutrition.Portion);
        Assert.Equal(2, nutrition.Counted);
        Assert.Empty(nutrition.NotCounted);
    }

    [Fact]
    public void Of_Pieces_IsPerPiece()
    {
        var nutrition = RecipeNutrition.Of(Pancakes, 12, YieldUnit.Pieces);

        Assert.Equal(70m, nutrition.Kcal);
        Assert.Equal(YieldUnit.Pieces, nutrition.Portion);
    }

    [Fact]
    public void Of_OneTin_IsTheWholeRecipe()
    {
        var nutrition = RecipeNutrition.Of(Pancakes, 1, YieldUnit.Tins);

        Assert.Equal(840m, nutrition.Kcal);
        Assert.Equal(YieldUnit.Tins, nutrition.Portion);
    }

    [Fact]
    public void Of_LinesItCannotCount_AreNamedOnceAndTheRestStillAdds()
    {
        RecipeIngredientLine[] lines =
        [
            Line(200m, Unit.Gram, Flour),
            Line(null, Unit.None, Dragon),
            Line(100m, Unit.Gram, Dragon),
            Line(1m, Unit.Piece, Lemon),
            Line(null, Unit.Pinch, Flour),
        ];

        var nutrition = RecipeNutrition.Of(lines, 2, YieldUnit.People);

        Assert.Equal(350m, nutrition.Kcal);
        Assert.Equal(1, nutrition.Counted);
        Assert.Equal(["dragon fruit powder", "lemon", "flour"], nutrition.NotCounted.Select(ingredient => ingredient.NameEn));
    }

    [Fact]
    public void Of_NothingCountable_ShowsOnlyWhatWasNotCounted()
    {
        var nutrition = RecipeNutrition.Of([Line(1m, Unit.None, Dragon), Line(null, Unit.Gram, Flour)], 4, YieldUnit.People);

        Assert.Equal(0, nutrition.Counted);
        Assert.False(nutrition.IsEmpty);
        Assert.Equal(2, nutrition.NotCounted.Count);
    }

    [Fact]
    public void Of_NoLines_IsEmpty()
    {
        Assert.True(RecipeNutrition.Of([], 4, YieldUnit.People).IsEmpty);
    }

    [Fact]
    public void Of_ZeroYield_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RecipeNutrition.Of(Pancakes, 0, YieldUnit.People));
    }
}
