using System.Xml.Linq;
using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The words for batches and pieces that the recipe page, cooking mode, print and the shopping list share, and for the ready-in range.</summary>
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
    public void Pieces_WholeOrHalfBatches_CountWholePiecesAndSayAboutForAFraction(double servings, string expected) =>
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

    [Theory]
    [InlineData(5, "5 min")]
    [InlineData(45, "45 min")]
    [InlineData(60, "1 h")]
    [InlineData(75, "1 h 15 min")]
    [InlineData(300, "5 h")]
    [InlineData(1440, "24 h")]
    [InlineData(2880, "2 days")]
    [InlineData(10080, "7 days")]
    public void ReadyTime_MinutesHoursAndDays_ReadsTheShortestWords(int minutes, string expected) =>
        Assert.Equal(expected, RecipeText.ReadyTime(English, minutes));

    [Theory]
    [InlineData(null, null, "Any time")]
    [InlineData(null, 45, "Up to 45 min")]
    [InlineData(60, null, "At least 1 h")]
    [InlineData(15, 45, "15 min to 45 min")]
    [InlineData(30, 30, "Exactly 30 min")]
    public void ReadyRange_EachShape_SaysWhatIsOn(int? shortest, int? longest, string expected) =>
        Assert.Equal(expected, RecipeText.ReadyRange(English, shortest, longest));

    /// <summary>The shipped English texts, read from <c>Strings.resx</c>.</summary>
    private sealed class Words : IStringLocalizer<Strings>
    {
        private static readonly Dictionary<string, string> Texts = XDocument
            .Load(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", "Strings.resx")).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);

        public LocalizedString this[string name] => new(name, Texts[name]);

        public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(Texts[name], arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
