using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The food rules mark on a recipe card, on both lists, and the help texts of "Fits my food rules"
/// (docs/features/food-rules.md). The client has no component tests, so the markup is read as text.
/// </summary>
public sealed class FoodFitsMarkupTests
{
    private static readonly string Components = Path.Combine(Repository.Root(), "src", "RSipe.Client", "Components");

    [Theory]
    [InlineData("RecipeCardList.razor", "recipe")]
    [InlineData("AtHomeRecipeList.razor", "summary")]
    public void TheCard_SaysAVariationFits_InTheLookOfFitsWithSwaps(string file, string card)
    {
        var list = File.ReadAllText(Path.Combine(Components, file));

        Assert.Contains($"var fits = {card}.FitsWithSwaps || {card}.FitsWithVariation;", list, StringComparison.Ordinal);
        Assert.Contains($"@Food[{card}.OnlyTooSpicy ? \"TooSpicy\" : {card}.FitsWithVariation ? \"FitsWithVariation\" : fits ? \"FitsWithSwaps\" : \"BreaksRules\"]", list, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("FoodStrings.resx", "Fits with a variation", "A recipe that fits with a variation or swaps stays.")]
    [InlineData("FoodStrings.nl.resx", "Past met een variant", "Een recept dat past met een variant of vervangers blijft staan.")]
    public void TheMarkAndTheHelpTexts_ReadInBothLanguages(string file, string mark, string help)
    {
        var texts = ResourceTexts.Read(file);

        Assert.Equal(mark, texts["FitsWithVariation"]);
        foreach (var key in new[] { "FitsHelp", "FitsHelpGroup", "FitsHelpPeople" })
        {
            Assert.EndsWith(help, texts[key], StringComparison.Ordinal);
        }
    }
}
