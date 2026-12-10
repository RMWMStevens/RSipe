using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class VariationCodeCheckTests
{
    private static IngredientName Item(int id, string name, DietLevel? diet, Allergens? allergens) =>
        new(id, name, null, name, null, diet, allergens);

    private static readonly IngredientName Tofu = Item(1, "tofu", DietLevel.Vegan, Allergens.Soybeans);
    private static readonly IngredientName Egg = Item(2, "egg", DietLevel.Vegetarian, Allergens.Eggs);
    private static readonly IngredientName Fish = Item(3, "fish sauce", DietLevel.Fish, Allergens.Fish);
    private static readonly IngredientName Bread = Item(4, "bread", DietLevel.Vegan, Allergens.Gluten);
    private static readonly IngredientName Cream = Item(5, "cream", DietLevel.Vegetarian, Allergens.Milk);
    private static readonly IngredientName Typed = Item(6, "black garlic", null, null);

    private static string[] Names(IEnumerable<CodeMisfit> misfits) => [.. misfits.Select(misfit => $"{misfit.Ingredient.NameEn}{(misfit.NoLabel ? "?" : "")}")];

    [Fact]
    public void Misfits_Vegan_NamesEachIngredientThatIsNotVeganOrHasNoDiet()
    {
        var misfits = VariationCodeCheck.Misfits(VariationCode.Vegan, [Tofu, Egg, Fish, Typed]);

        Assert.Equal(["egg", "fish sauce", "black garlic?"], Names(misfits));
    }

    [Fact]
    public void Misfits_Vegetarian_AcceptsVeganAndVegetarianOnly()
    {
        var misfits = VariationCodeCheck.Misfits(VariationCode.Vegetarian, [Tofu, Egg, Fish, Typed]);

        Assert.Equal(["fish sauce", "black garlic?"], Names(misfits));
    }

    [Fact]
    public void Misfits_GlutenFree_LooksAtTheGlutenTag()
    {
        var misfits = VariationCodeCheck.Misfits(VariationCode.GlutenFree, [Tofu, Bread, Typed, Item(7, "rice", DietLevel.Vegan, Allergens.None)]);

        Assert.Equal(["bread", "black garlic?"], Names(misfits));
    }

    [Fact]
    public void Misfits_DairyFree_LooksAtTheMilkTag()
    {
        var misfits = VariationCodeCheck.Misfits(VariationCode.DairyFree, [Tofu, Cream, Typed]);

        Assert.Equal(["cream", "black garlic?"], Names(misfits));
    }

    [Theory]
    [InlineData(VariationCode.Spicy)]
    [InlineData(VariationCode.Other)]
    public void Misfits_SpicyAndOther_AreNotChecked(VariationCode code)
    {
        Assert.Empty(VariationCodeCheck.Misfits(code, [Fish, Cream, Typed]));
    }

    [Fact]
    public void Misfits_AnIngredientTwice_IsNamedOnce()
    {
        Assert.Equal(["egg"], Names(VariationCodeCheck.Misfits(VariationCode.Vegan, [Egg, Egg])));
    }
}
