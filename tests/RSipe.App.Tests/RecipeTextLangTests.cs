using System.Globalization;
using RSipe.Client.Components;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The <c>lang</c> value of recipe text on the client (WCAG 3.1.2): marked only when it differs from the app's language.</summary>
public sealed class RecipeTextLangTests
{
    private static RecipeDetails Recipe(string? language, params ContributedVariation[] contributed) => new(
        5, "Satay", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
        SourceKind.Own, null, null, null, false, true, "Ann", 3,
        [new RecipeIngredientLine(1m, Unit.Piece, new IngredientName(1, "onion", null, "onion", null), null, null, false)],
        [new RecipeStep("Chop the onion.", null, false)], [], contributed,
        Language: language);

    private static ContributedVariation Contributed(int id, string name, string? language) => new(
        id, "Bas", false, false, false, new RecipeVariation(name, [], []), [], language);

    private static T InAppLanguage<T>(string culture, Func<T> run)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            return run();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Theory]
    [InlineData("nl", "en", "en")]
    [InlineData("nl", "nl", null)]
    [InlineData("en", "nl", "nl")]
    [InlineData("en", "en", null)]
    [InlineData("nl", null, null)]
    [InlineData("nl", "", null)]
    [InlineData("nl", "fr", null)]
    public void LangFor_IsTheWrittenLanguage_OnlyWhenItDiffersFromTheApps(string app, string? written, string? expected)
    {
        Assert.Equal(expected, InAppLanguage(app, () => RecipeText.LangFor(written)));
    }

    [Fact]
    public void LangOf_TheOriginal_HasTheRecipesLanguage_ATranslatedCopyHasNone()
    {
        var source = Recipe("en");
        var copy = source with { Name = "Saté" };

        Assert.Equal("en", InAppLanguage("nl", () => RecipeText.LangOf(source, source)));
        Assert.Null(InAppLanguage("nl", () => RecipeText.LangOf(source, copy)));
    }

    [Fact]
    public void NameLang_AName_IsInTheWrittenLanguage_OnlyWhileItIsTheOriginalsName()
    {
        Assert.Equal("en", InAppLanguage("nl", () => RecipeText.NameLang("Satay", "Satay", "en")));
        Assert.Null(InAppLanguage("nl", () => RecipeText.NameLang("Saté", "Satay", "en")));
    }

    [Fact]
    public void VariationLang_AContributedVariation_HasItsOwnLanguage()
    {
        var source = Recipe("en", Contributed(7, "Extra pittig", "nl"), Contributed(8, "Extra spicy", "en"));

        Assert.Equal("nl", InAppLanguage("en", () => RecipeText.VariationLang(source, source, -7)));
        Assert.Null(InAppLanguage("nl", () => RecipeText.VariationLang(source, source, -7)));
        Assert.Equal("en", InAppLanguage("nl", () => RecipeText.VariationLang(source, source, -8)));
    }

    [Fact]
    public void VariationLang_ATranslatedName_HasNone_AVariationMissingFromTheOriginal_HasNone()
    {
        var source = Recipe("en", Contributed(7, "Extra pittig", "nl"));
        var translated = source with { ContributedVariations = [Contributed(7, "Extra spicy", "nl")] };
        var unknown = source with { ContributedVariations = [Contributed(9, "Extra pittig", "nl")] };

        Assert.Null(InAppLanguage("en", () => RecipeText.VariationLang(source, translated, -7)));
        Assert.Null(InAppLanguage("en", () => RecipeText.VariationLang(source, unknown, -9)));
    }

    [Fact]
    public void VariationNameLang_TheAuthorsByPlace_AContributedOneByNumber_NoneForTheOriginalOrAnUnknownNumber()
    {
        var source = Recipe("en", Contributed(7, "Extra pittig", "nl")) with { Variations = [new RecipeVariation("Vegan", [], [])] };
        var translated = source with { Variations = [new RecipeVariation("Veganistisch", [], [])] };

        Assert.Equal("en", InAppLanguage("nl", () => RecipeText.VariationNameLang(source, source, 1)));
        Assert.Null(InAppLanguage("nl", () => RecipeText.VariationNameLang(source, translated, 1)));
        Assert.Equal("nl", InAppLanguage("en", () => RecipeText.VariationNameLang(source, source, -7)));
        Assert.Null(InAppLanguage("nl", () => RecipeText.VariationNameLang(source, source, 0)));
        Assert.Null(InAppLanguage("nl", () => RecipeText.VariationNameLang(source, source, 2)));
        Assert.Null(InAppLanguage("nl", () => RecipeText.VariationNameLang(source, source, -9)));
    }

    [Fact]
    public void VariationLang_NoContributedVariationPicked_FollowsTheRecipe()
    {
        var source = Recipe("en", Contributed(7, "Extra pittig", "nl"));

        Assert.Equal("en", InAppLanguage("nl", () => RecipeText.VariationLang(source, source, 0)));
    }
}
