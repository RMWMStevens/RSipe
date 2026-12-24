using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Tests.Shopping;

/// <summary>The shopping sum with the At home list: what is taken off, what is covered, and the tap that puts it back (R8, R10).</summary>
public sealed class ShoppingSumAtHomeTests
{
    private static readonly IngredientName Salmon = new(8, "zalmfilet", null, "salmon fillet", null,
        Nutrition: new IngredientNutrition(208, 20, 0, 13, GramsPerPiece: 125));

    private static readonly IngredientName Salt = new(9, "zout", null, "salt", null);

    // A recipe that needs 1000 g of salmon fillet, in packs of 250 g.
    private static ShoppingRecipe Dish() =>
        ShoppingKit.Recipe(1, "Salmon dish", 4, 4, ShoppingKit.Line(Salmon, 1000, Unit.Gram, pack: new PackSize(250, Unit.Gram)));

    private static AtHomeItem AtHome(int count) =>
        new(1, Salmon, null, count, new PackSize(250, Unit.Gram), false);

    private static ShoppingResult Sum(ShoppingRecipe recipe, AtHomeItem[] atHome, params int[] moved) =>
        ShoppingSum.Of([recipe], new HashSet<int>(moved), "en", atHome);

    [Fact]
    public void Sum_WithAtHome_SubtractsItAndKeepsThePartsWhole()
    {
        var result = Sum(Dish(), [AtHome(3)]);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(250, Unit.Gram)], line.Amounts);
        Assert.Equal(1, line.Packs!.Count);
        Assert.Equal([new ShoppingAmount(1000, Unit.Gram)], line.Parts[0].Amounts);
        Assert.Empty(result.Covered);
    }

    [Fact]
    public void Sum_EnoughAtHome_PutsTheIngredientInCovered()
    {
        var result = Sum(Dish(), [AtHome(4)]);

        Assert.Empty(result.Lines);
        var covered = Assert.Single(result.Covered);
        Assert.Equal(Salmon.Id, covered.Ingredient.Id);
        Assert.Equal([new ShoppingAmount(1000, Unit.Gram)], covered.AtHome);
    }

    [Fact]
    public void Sum_AStapleAtHome_ShowsInCoveredNotInStaples()
    {
        var recipe = ShoppingKit.Recipe(1, "Salt dish", 4, 4, ShoppingKit.Line(Salt, 10, Unit.Gram, staple: true));
        var atHome = new AtHomeItem(1, Salt, null, 1, new PackSize(500, Unit.Gram), false);

        var result = Sum(recipe, [atHome]);

        Assert.Empty(result.Lines);
        Assert.Empty(result.Staples);
        Assert.Equal(Salt.Id, Assert.Single(result.Covered).Ingredient.Id);
    }

    [Fact]
    public void Sum_AnIngredientMovedBack_PutsTheFullAmountOnTheList()
    {
        var result = Sum(Dish(), [AtHome(4)], Salmon.Id);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(1000, Unit.Gram)], line.Amounts);
        Assert.Empty(result.Covered);
    }

    [Fact]
    public void Sum_AReadyToEatItem_ChangesNothing()
    {
        var ready = new AtHomeItem(1, null, "Frozen pizza", 2, null, false);

        var result = Sum(Dish(), [ready]);

        var line = Assert.Single(result.Lines);
        Assert.Equal([new ShoppingAmount(1000, Unit.Gram)], line.Amounts);
        Assert.Empty(result.Covered);
    }
}
