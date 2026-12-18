using System.Globalization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Tests.Shopping;

/// <summary>Synthetic recipes and ingredients for the shopping list tests.</summary>
internal static class ShoppingKit
{
    public static readonly IngredientName Onion = new(1, "ui", "uien", "onion", "onions");
    public static readonly IngredientName Chicken = new(2, "kipfilet", null, "chicken breast", null);
    public static readonly IngredientName Salt = new(3, "zout", null, "salt", null);
    public static readonly IngredientName Banana = new(4, "banaan", "bananen", "banana", "bananas");
    public static readonly IngredientName Milk = new(5, "melk", null, "milk", null);
    public static readonly IngredientName Apple = new(6, "appel", "appels", "apple", "apples");
    public static readonly IngredientName Mystery = new(7, "zeewier", null, "seaweed", null);

    /// <summary>The words after a number, as the app's resource file has them (English).</summary>
    private static string UnitAfter(Unit unit, decimal amount) => unit switch
    {
        Unit.Gram => "g",
        Unit.Kilogram => "kg",
        Unit.Millilitre => "ml",
        Unit.Litre => "l",
        Unit.Tablespoon => "tbsp",
        Unit.Teaspoon => "tsp",
        Unit.Pinch => amount == 1 ? "pinch" : "pinches",
        _ => "",
    };

    /// <summary>An amount and its unit in the numbers of <paramref name="culture"/>, as the app's <c>RecipeText.Amount</c> writes it.</summary>
    public static Func<decimal, Unit, string> AmountIn(CultureInfo culture) => (value, unit) =>
    {
        var number = AmountText.Format(value, unit, culture);
        var after = UnitAfter(unit, value);
        return after.Length == 0 ? number : $"{number} {after}";
    };

    public static RecipeIngredientLine Line(
        IngredientName ingredient, decimal? amount, Unit unit, SupermarketSection? section = SupermarketSection.VegetablesFruit,
        bool staple = false, bool dontScale = false, PackSize? pack = null) =>
        new(amount, unit, ingredient, null, null, dontScale, section, staple, pack);

    public static ShoppingRecipe Recipe(int id, string name, int yield, decimal servings, params RecipeIngredientLine[] lines) =>
        RecipeOf(YieldUnit.People, id, name, yield, servings, lines);

    /// <summary>A recipe in pieces: it counts batches, and <paramref name="servings"/> are pieces.</summary>
    public static ShoppingRecipe Cookies(int id, string name, int yield, decimal servings, params RecipeIngredientLine[] lines) =>
        RecipeOf(YieldUnit.Pieces, id, name, yield, servings, lines);

    private static ShoppingRecipe RecipeOf(YieldUnit unit, int id, string name, int yield, decimal servings, RecipeIngredientLine[] lines)
    {
        var recipe = Details(unit, id, name, yield, lines);
        return new ShoppingRecipe(recipe, servings, RecipeVariations.Apply(recipe, RecipeVariations.Original, "en"));
    }

    /// <summary>A recipe with these lines and no steps, for the variation and swap tests.</summary>
    public static RecipeDetails Details(YieldUnit unit, int id, string name, int yield, RecipeIngredientLine[] lines, params RecipeVariation[] variations) =>
        new(id, name, null, RecipeTypes.Dinner, yield, unit, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, false, null, 1, lines, [], variations, []);

    public static ShoppingResult Sum(IEnumerable<ShoppingRecipe> recipes, params int[] movedStaples) =>
        ShoppingSum.Of(recipes, new HashSet<int>(movedStaples), "en");

    public static string LineOf(ShoppingLine line, string language = "en", CultureInfo? culture = null) =>
        ShoppingLineText.Of(line.Ingredient, line.Amounts, language, AmountIn(culture ?? CultureInfo.InvariantCulture), line.Packs);
}
