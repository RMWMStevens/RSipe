using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// What the client shows of the spice limit (docs/features/highest-spice-level.md): the field on both forms, the lines of
/// the food rules block, the card's mark, the group page's summary and the filter's switch, with the words in both
/// languages. The client has no component tests, so the markup is read as text.
/// </summary>
public sealed class SpiceLimitMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Markup(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Theory]
    [InlineData("FoodStrings.resx", "BlockTooSpicy", "Too spicy ({0}): {1}")]
    [InlineData("FoodStrings.resx", "BlockSpiceYou", "for you (at most {0})")]
    [InlineData("FoodStrings.resx", "BlockSpicePerson", "{0} (at most {1})")]
    [InlineData("FoodStrings.resx", "BlockSpiceGroup", "rule of group {0} (at most {1})")]
    [InlineData("FoodStrings.resx", "BlockHot", "Hot ingredients: {0}. Use less, or leave them out.")]
    [InlineData("FoodStrings.resx", "BlockSpicyVariation", "Check how spicy this is: the level is that of the original recipe, and this variation is marked Spicy.")]
    [InlineData("FoodStrings.resx", "TooSpicy", "Too spicy")]
    [InlineData("FoodStrings.resx", "SpiceMaxNone", "No limit")]
    [InlineData("FoodStrings.resx", "SpiceMaxHelp", "Warns about a recipe that its author marked spicier than this. A recipe without a spice level gives no warning.")]
    [InlineData("FoodStrings.resx", "PersonRulesSpice", "at most {0}")]
    [InlineData("Strings.resx", "SpiceMaxField", "Spice, at most")]
    [InlineData("FoodStrings.nl.resx", "BlockTooSpicy", "Te pittig ({0}): {1}")]
    [InlineData("FoodStrings.nl.resx", "BlockSpiceYou", "voor jou (hoogstens {0})")]
    [InlineData("FoodStrings.nl.resx", "BlockSpicePerson", "{0} (hoogstens {1})")]
    [InlineData("FoodStrings.nl.resx", "BlockSpiceGroup", "regel van groep {0} (hoogstens {1})")]
    [InlineData("FoodStrings.nl.resx", "BlockHot", "Hete ingrediënten: {0}. Gebruik er minder van, of laat ze weg.")]
    [InlineData("FoodStrings.nl.resx", "BlockSpicyVariation", "Controleer hoe pittig dit is: het niveau is dat van het originele recept, en deze variant heet Pittig.")]
    [InlineData("FoodStrings.nl.resx", "TooSpicy", "Te pittig")]
    [InlineData("FoodStrings.nl.resx", "SpiceMaxNone", "Geen grens")]
    [InlineData("FoodStrings.nl.resx", "SpiceMaxHelp", "Waarschuwt bij een recept dat volgens de maker pittiger is dan dit. Een recept zonder pittigheid geeft geen waarschuwing.")]
    [InlineData("FoodStrings.nl.resx", "PersonRulesSpice", "hoogstens {0}")]
    [InlineData("Strings.nl.resx", "SpiceMaxField", "Pittig, hoogstens")]
    public void TheTexts_ReadInBothLanguages(string file, string key, string text) =>
        Assert.Equal(text, ResourceTexts.Read(file)[key]);

    [Theory]
    [InlineData("FoodStrings.resx", "too spicy")]
    [InlineData("FoodStrings.nl.resx", "te pittig")]
    public void TheThreeHelpTextsOfTheFilter_NameSpice(string file, string words)
    {
        var texts = ResourceTexts.Read(file);

        foreach (var key in new[] { "FitsHelp", "FitsHelpGroup", "FitsHelpPeople" })
        {
            Assert.Contains(words, texts[key], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheForm_OffersNoLimitAndTheLevelsBelowHot_UnderTheDiet()
    {
        var fields = Markup("Components", "FoodRuleFields.razor");

        var diet = fields.IndexOf("Food[\"DietHelp\"]", StringComparison.Ordinal);
        var spice = fields.IndexOf("Text[\"SpiceMaxField\"]", StringComparison.Ordinal);
        Assert.InRange(diet, 0, spice);
        Assert.InRange(spice, 0, fields.IndexOf("Food[\"AvoidAllergensLegend\"]", StringComparison.Ordinal) is var allergens and >= 0 ? allergens : fields.Length);
        Assert.Contains("@SpiceChoice(RecipeSpice.None, Food[\"SpiceMaxNone\"])", fields, StringComparison.Ordinal);
        Assert.Contains("Where(option => option.Value != RecipeSpice.Hot)", fields, StringComparison.Ordinal);
        Assert.Contains("Food[\"SpiceMaxHelp\"]", fields, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("FoodRulesPage.razor", "@bind-SpiceMax=\"_spiceMax\"", "_share, _remember, _spiceMax)")]
    [InlineData("GroupPage.razor", "@bind-SpiceMax=\"_extraSpiceMax\"", "_extraSpiceMax)")]
    public void BothForms_BindAndSaveTheLimit(string page, string bind, string save)
    {
        var markup = Markup("Pages", page);

        Assert.Contains(bind, markup, StringComparison.Ordinal);
        Assert.Contains(save, markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBlock_SaysWhoWhatIsHotAndTheVariation_AndStartsOpen()
    {
        var block = Markup("Components", "FoodRuleBlock.razor");

        // A recipe that is only too spicy has no line to show, and still shows the block, open.
        Assert.Contains("@if (!Report.IsEmpty || Report.Spice is not null ||", block, StringComparison.Ordinal);
        Assert.Contains("Report.HasAvoid || Report.Spice is not null ||", block, StringComparison.Ordinal);
        Assert.Contains("Food[\"BlockTooSpicy\"", block, StringComparison.Ordinal);
        Assert.Contains("Food[\"BlockHot\"", block, StringComparison.Ordinal);
        Assert.Contains("Food[\"BlockSpicyVariation\"]", block, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("RecipePage.Variations.cs", "recipe.Spice, _applied.Code")]
    [InlineData("CookingPage.Loading.cs", "recipe.Spice, applied.Code")]
    public void ThePages_GiveTheReportTheLevelAndTheVariation(string page, string arguments)
    {
        var code = Markup("Pages", page);

        Assert.DoesNotContain("applied.Lines);", code, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(arguments, code, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGroupPage_ShowsAPersonsLimit()
    {
        var people = Markup("Components", "GroupPeopleRules.razor");

        Assert.Contains("Food[\"PersonRulesSpice\", RecipeText.Spice(Text, person.SpiceMax)]", people, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFilterSwitch_ShowsForOnlyALimit_ButTheSwapsDoNotWaitForOne()
    {
        Assert.Contains(
            "FoodStore.Checked.Merged.HasAvoidRules || FoodStore.Checked.Merged.SpiceMax != RecipeSpice.None || State.Fits",
            Markup("Components", "RecipeFilterPanel.razor"), StringComparison.Ordinal);
        // With only a limit nothing waits for the swaps, and nothing says that they failed to load.
        foreach (var file in new[] { Markup("Components", "FoodRulesNotice.razor"), Markup("Pages", "ShoppingPage.razor") })
        {
            Assert.Contains("HasAvoidRules", file, StringComparison.Ordinal);
            Assert.DoesNotContain("SpiceMax", file, StringComparison.Ordinal);
        }
    }
}
