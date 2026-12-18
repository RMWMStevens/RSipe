using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.App.Tests;

public sealed class ShoppingRecipeTextTests
{
    private static readonly IStringLocalizer<Strings> English = new EnglishWords();
    private static readonly IngredientName Butter = new(1, "boter", null, "butter", null);
    private static readonly IngredientName Margarine = new(2, "margarine", null, "plant butter", null);

    private static AppliedRecipe Applied(string? variation, bool swapped) =>
        new(variation, [], [], null, swapped ? [new MadeSwap(Butter, Margarine, LineCheck.Fits, null)] : null);

    [Fact]
    public void VariationAndSwaps_TheOriginalWithNoSwap_IsNull() =>
        Assert.Null(RecipeText.VariationAndSwaps(English, Applied(null, swapped: false)));

    [Fact]
    public void VariationAndSwaps_AVariationOnly_NamesIt() =>
        Assert.Equal("Vegan", RecipeText.VariationAndSwaps(English, Applied("Vegan", swapped: false)));

    [Fact]
    public void VariationAndSwaps_ASwapOnly_SaysWithSwaps() =>
        Assert.Equal("with swaps", RecipeText.VariationAndSwaps(English, Applied(null, swapped: true)));

    [Fact]
    public void VariationAndSwaps_AVariationAndASwap_NamesBoth() =>
        Assert.Equal("Vegan, with swaps", RecipeText.VariationAndSwaps(English, Applied("Vegan", swapped: true)));
}
