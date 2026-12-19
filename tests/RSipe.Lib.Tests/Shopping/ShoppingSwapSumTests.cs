using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using RSipe.Lib.Swaps;
using static RSipe.Lib.Tests.Shopping.ShoppingKit;

namespace RSipe.Lib.Tests.Shopping;

/// <summary>The sum of recipes as the recipe page reads them: a variation, with the member's swaps on top.</summary>
public sealed class ShoppingSwapSumTests
{
    private static readonly IngredientName Butter = new(10, "boter", null, "butter", null, DietLevel.Vegetarian, Allergens.Milk);
    private static readonly IngredientName Cow = new(14, "koemelk", null, "cow's milk", null, DietLevel.Vegetarian, Allergens.Milk);
    private static readonly IngredientName PlantButter = new(11, "plantaardige boter", null, "plant butter", null, DietLevel.Vegan, Allergens.None);
    private static readonly IngredientName SoyDrink = new(12, "sojadrank", null, "soy drink", null, DietLevel.Vegan, Allergens.Soybeans);
    private static readonly IngredientName Leek = new(13, "prei", null, "leek", null, DietLevel.Vegan, Allergens.None);

    private static readonly CatalogueSwap[] Swaps =
    [
        new(1, Butter, PlantButter, 1, null, null, null, SupermarketSection.DairyEggs, false, new PackSize(250, Unit.Gram)),
        new(2, Cow, SoyDrink, 1, null, null, null, SupermarketSection.DairyEggs, true, null),
    ];

    private static readonly RecipeIngredientLine[] Lines =
    [
        Line(Butter, 300, Unit.Gram, SupermarketSection.DairyEggs, pack: new PackSize(250, Unit.Gram)),
        Line(Cow, 200, Unit.Millilitre, SupermarketSection.DairyEggs),
        Line(Onion, 2, Unit.Piece),
        Line(Salt, 1, Unit.Pinch, null, staple: true),
    ];

    // "Vegan" replaces the onion with a leek.
    private static readonly RecipeVariation Vegan = new(
        "Vegan", [new RecipeVariationChange(VariationChangeKind.Replace, 2, Line(Leek, 2, Unit.Piece, SupermarketSection.VegetablesFruit))], [], VariationCode.Vegan);

    private static ShoppingResult Sum(ShoppingPick pick, FoodRules rules, IReadOnlyList<CatalogueSwap>? swaps)
    {
        var recipe = Details(YieldUnit.People, 1, "Pasta carbonara", 4, Lines, Vegan);
        return ShoppingKit.Sum([ShoppingVariation.Apply(pick, recipe, recipe, rules, swaps, "en")]);
    }

    private static readonly FoodRules AvoidsMilk = new(null, Allergens.Milk, [], []);

    [Fact]
    public void Of_ASwappedLine_SortsInTheNewIngredientsSectionWithItsPacks()
    {
        var result = Sum(new ShoppingPick(1, 4), AvoidsMilk, Swaps);

        var butter = Assert.Single(result.Lines, line => line.Ingredient.Id == PlantButter.Id);
        Assert.Equal(SupermarketSection.DairyEggs, butter.Section);
        Assert.Equal("300 g plant butter (2 × 250 g)", LineOf(butter));
        Assert.DoesNotContain(result.Lines, line => line.Ingredient.Id == Butter.Id);
    }

    [Fact]
    public void Of_ASwappedStaple_IsUnderYoullAlsoNeed_NotOnTheList()
    {
        var result = Sum(new ShoppingPick(1, 4), AvoidsMilk, Swaps);

        Assert.Contains(result.Staples, line => line.Ingredient.Id == SoyDrink.Id);
        Assert.DoesNotContain(result.Lines, line => line.Ingredient.Id == SoyDrink.Id);
    }

    [Fact]
    public void Of_APartNamesWhatItsLineStandsInPlaceOf()
    {
        var result = Sum(new ShoppingPick(1, 4, 1, "Vegan"), AvoidsMilk, Swaps);

        Assert.Equal([Butter], Assert.Single(result.Lines, line => line.Ingredient.Id == PlantButter.Id).Parts.Single().Replaced);
        Assert.Equal([Onion], Assert.Single(result.Lines, line => line.Ingredient.Id == Leek.Id).Parts.Single().Replaced);
    }

    [Fact]
    public void Export_ShowsTheSwappedLinesPlain_WithNoInsteadOf()
    {
        var result = Sum(new ShoppingPick(1, 4, 1, "Vegan"), AvoidsMilk, Swaps);

        var text = ShoppingLineText.Export(result.Lines, "en", AmountIn(System.Globalization.CultureInfo.InvariantCulture));

        Assert.Contains("300 g plant butter (2 × 250 g)", text);
        Assert.DoesNotContain("instead", text);
        Assert.DoesNotContain("Vegan", text);
    }

    [Fact]
    public void Of_TheVariationsLines_ReplaceTheOnesItChanges()
    {
        var result = Sum(new ShoppingPick(1, 4, 1, "Vegan"), FoodRules.None, null);

        Assert.DoesNotContain(result.Lines, line => line.Ingredient.Id == Onion.Id);
        Assert.Equal(Leek.Id, Assert.Single(result.Lines, line => line.Ingredient.Id == Leek.Id).Ingredient.Id);
        Assert.Equal(Butter.Id, Assert.Single(result.Lines, line => line.Ingredient.Id == Butter.Id).Ingredient.Id);
    }

    [Fact]
    public void Of_SwapsOff_SumsTheRecipeAsWritten()
    {
        var result = Sum(new ShoppingPick(1, 4, null, null, true), AvoidsMilk, Swaps);

        Assert.Contains(result.Lines, line => line.Ingredient.Id == Butter.Id);
        Assert.DoesNotContain(result.Lines, line => line.Ingredient.Id == PlantButter.Id);
        Assert.All(result.Lines.SelectMany(line => line.Parts), part => Assert.Empty(part.Replaced));
    }
}
