using Microsoft.Extensions.Localization;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The words for batches and pieces that the recipe page, cooking mode, print and the shopping list share.</summary>
public sealed class RecipeTextBatchTests
{
    private static readonly IStringLocalizer<Strings> English = new Words();

    [Theory]
    [InlineData(0.5, "½ batch")]
    [InlineData(1, "1 batch")]
    [InlineData(2, "2 batches")]
    [InlineData(40, "40 batches")]
    public void Batches_HalfAndWholeNumbers_ShowHalfSignAndPlural(double batches, string expected) =>
        Assert.Equal(expected, RecipeText.Batches(English, (decimal)batches));

    [Theory]
    [InlineData(50, "50 pieces")]
    [InlineData(12.5, "about 12 pieces")]
    [InlineData(1, "1 piece")]
    [InlineData(1.5, "about 1 piece")]
    [InlineData(0.5, "")]
    public void Pieces_RoundsDownAndSaysAbout(double servings, string expected) =>
        Assert.Equal(expected, RecipeText.Pieces(English, (decimal)servings));

    [Theory]
    [InlineData(YieldUnit.Pieces, 25, 50, "2 batches (50 pieces)")]
    [InlineData(YieldUnit.Pieces, 25, 25, "1 batch (25 pieces)")]
    [InlineData(YieldUnit.Pieces, 25, 12.5, "½ batch (about 12 pieces)")]
    [InlineData(YieldUnit.Pieces, 1, 0.5, "½ batch")]
    [InlineData(YieldUnit.People, 4, 6, "6 people")]
    [InlineData(YieldUnit.Tins, 1, 1, "1 tin")]
    public void ServingsWithPieces_BatchesGetTheirPieces(YieldUnit unit, int recipeYield, double servings, string expected) =>
        Assert.Equal(expected, RecipeText.ServingsWithPieces(English, unit, recipeYield, (decimal)servings));

    [Theory]
    [InlineData(YieldUnit.Pieces, 25, 25, "batch · 25 pieces")]
    [InlineData(YieldUnit.Pieces, 25, 12.5, "batch · about 12 pieces")]
    [InlineData(YieldUnit.Pieces, 25, 75, "batches · 75 pieces")]
    [InlineData(YieldUnit.People, 4, 6, "people")]
    [InlineData(YieldUnit.People, 4, 1, "person")]
    public void StepperUnit_NamesWhatIsCounted(YieldUnit unit, int recipeYield, double servings, string expected) =>
        Assert.Equal(expected, RecipeText.StepperUnit(English, unit, recipeYield, (decimal)servings));

    [Theory]
    [InlineData(YieldUnit.Pieces, 25, 12.5, "½")]
    [InlineData(YieldUnit.Pieces, 25, 25, "1")]
    [InlineData(YieldUnit.Pieces, 25, 75, "3")]
    [InlineData(YieldUnit.People, 4, 6, "6")]
    public void StepperField_ShowsBatchesOrServings(YieldUnit unit, int recipeYield, double servings, string expected) =>
        Assert.Equal(expected, RecipeText.StepperField(unit, recipeYield, (decimal)servings));

    /// <summary>The English texts of the keys these helpers read.</summary>
    private sealed class Words : IStringLocalizer<Strings>
    {
        private static readonly Dictionary<string, string> Texts = new()
        {
            ["BatchOne"] = "batch",
            ["BatchMany"] = "batches",
            ["PiecesAbout"] = "about {0}",
            ["YieldPieces"] = "pieces",
            ["YieldPiecesOne"] = "piece",
            ["YieldPeople"] = "people",
            ["YieldPeopleOne"] = "person",
            ["YieldTins"] = "tins",
            ["YieldTinsOne"] = "tin",
        };

        public LocalizedString this[string name] => new(name, Texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(Texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
