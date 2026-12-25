using RSipe.Lib.AtHome;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Tests.Shopping;

namespace RSipe.Lib.Tests.AtHome;

// What the Cooked sheet fills in under "Used from At home" (R19), one test per case.
public sealed class AtHomeCookedTests
{
    private static readonly IngredientName Salmon = new(1, "zalmfilet", null, "salmon fillet", null,
        Nutrition: new IngredientNutrition(208m, 20m, 0m, 13m, GramsPerPiece: 125m));
    private static readonly IngredientName Milk = new(2, "kokosmelk", null, "coconut milk", null);

    private static AtHomeItem Item(int id, IngredientName ingredient, int count, int? amount = null, Unit unit = Unit.Gram) =>
        new(id, ingredient, null, count, amount is { } size ? new PackSize(size, unit) : null, false);

    // A recipe for 2, cooked for `servings`.
    private static int[] Packs(decimal servings, IReadOnlyList<AtHomeItem> items, params RecipeIngredientLine[] lines) =>
        [.. AtHomeCooked.Of(ShoppingKit.Recipe(1, "Curry", 2, servings, lines), items).Select(used => used.Packs)];

    private static RecipeIngredientLine Line(IngredientName ingredient, decimal? amount, Unit unit, bool staple = false) =>
        ShoppingKit.Line(ingredient, amount, unit, staple: staple);

    [Fact]
    public void Of_APartOfAPack_RoundsUp_AtTheMealsServings()
    {
        AtHomeItem[] items = [Item(1, Salmon, 5, 250)];

        Assert.Equal([1], Packs(2, items, Line(Salmon, 200, Unit.Gram)));
        // Twice the servings need 400 g: 2 packs.
        Assert.Equal([2], Packs(4, items, Line(Salmon, 200, Unit.Gram)));
        // Exactly one pack stays one.
        Assert.Equal([1], Packs(2, items, Line(Salmon, 250, Unit.Gram)));
    }

    [Fact]
    public void Of_MoreNeededThanThere_TakesWhatIsThere() =>
        Assert.Equal([2], Packs(2, [Item(1, Salmon, 2, 250)], Line(Salmon, 2000, Unit.Gram)));

    [Fact]
    public void Of_ANeedInPieces_ComparesThroughTheGramsPerPiece() =>
        // 3 pieces of 125 g are 375 g: 2 packs of 250 g.
        Assert.Equal([2], Packs(2, [Item(1, Salmon, 4, 250)], Line(Salmon, 3, Unit.Piece)));

    [Fact]
    public void Of_AmountsThatCantBeCompared_TakesOne() =>
        // No grams per cup or per piece: millilitres and pieces don't compare.
        Assert.Equal([1], Packs(2, [Item(1, Milk, 3, 400, Unit.Millilitre)], Line(Milk, 2, Unit.Piece)));

    [Fact]
    public void Of_ARecipeWithoutAnAmount_TakesOne() =>
        Assert.Equal([1], Packs(2, [Item(1, Salmon, 3, 250)], Line(Salmon, null, Unit.None)));

    [Fact]
    public void Of_AnItemWithoutAnAmount_TakesAllOfIt() =>
        Assert.Equal([2], Packs(2, [Item(1, Milk, 2)], Line(Milk, 100, Unit.Millilitre)));

    [Fact]
    public void Of_TwoRowsOfOneIngredient_AreUsedInTurn()
    {
        AtHomeItem[] items = [Item(1, Salmon, 1, 250), Item(2, Salmon, 3, 200)];

        // 500 g: the one pack of 250 g, then 2 packs of 200 g for the other 250 g.
        Assert.Equal([1, 2], Packs(2, items, Line(Salmon, 500, Unit.Gram)));
        // The first row is enough: the second stays.
        Assert.Equal([1, 0], Packs(2, items, Line(Salmon, 200, Unit.Gram)));
    }

    [Fact]
    public void Of_ARowInTheNeedsUnit_GoesBeforeAnEarlierRowThatCantBeCompared() =>
        Assert.Equal([0, 2], Packs(2, [Item(1, Milk, 3, 500, Unit.Millilitre), Item(2, Milk, 4, 1, Unit.Piece)], Line(Milk, 2, Unit.Piece)));

    [Fact]
    public void Of_ANeedInTwoUnits_TakesTheUnitThatMatches()
    {
        AtHomeItem[] items = [Item(1, Milk, 5, 250, Unit.Millilitre)];

        // 600 ml needs 3 packs; the piece has nothing to compare with.
        Assert.Equal([3], Packs(2, items, Line(Milk, 600, Unit.Millilitre), Line(Milk, 1, Unit.Piece)));
    }

    [Fact]
    public void Of_ANeedInTwoUnitsThatCompare_AddsThemUp_AndRoundsUpOnce()
    {
        // 200 g and 2 pieces of 125 g are 450 g: 2 packs of 250 g.
        Assert.Equal([2], Packs(2, [Item(1, Salmon, 5, 250)], Line(Salmon, 200, Unit.Gram), Line(Salmon, 2, Unit.Piece)));
        // 100 g and 1 piece are 225 g: one opened pack holds both.
        Assert.Equal([1], Packs(2, [Item(1, Salmon, 5, 250)], Line(Salmon, 100, Unit.Gram), Line(Salmon, 1, Unit.Piece)));
    }

    [Fact]
    public void Of_AStapleCounts_AndAnIngredientTheRecipeDoesNotUseStaysAway()
    {
        AtHomeItem[] items = [Item(1, Salmon, 3, 250), Item(2, Milk, 1, 400, Unit.Millilitre), new(3, null, "Frozen pizza", 2, null, false)];

        var used = AtHomeCooked.Of(ShoppingKit.Recipe(1, "Curry", 2, 2, Line(Milk, 400, Unit.Millilitre, staple: true)), items);

        var one = Assert.Single(used);
        Assert.Equal((2, 1), (one.Item.Id, one.Packs));
    }
}
