using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.Lib.Tests.Translation;

// The texts of a recipe, by key, and the copies that readers in the other language see.
public sealed class RecipeTranslatorTests
{
    private static readonly IngredientName Chicken = new(1, "kippendij", null, "chicken thigh", null);
    private static readonly IngredientName Onion = new(2, "ui", null, "onion", null);
    private static readonly IngredientName Tofu = new(3, "tofu", null, "tofu", null);

    // An English satay recipe with a section heading, notes and a Vegan variation, as the proof data of the design says.
    private static RecipeDetails Satay(IReadOnlyList<ContributedVariation>? contributed = null) => new(
        7,
        "Chicken satay",
        "Sweet and spicy.",
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        40,
        StepLayout.OneList,
        SourceKind.Website,
        "Satay Corner",
        null,
        "https://example.com/satay",
        false,
        true,
        "Test cook",
        3,
        [
            new RecipeIngredientLine(600m, Unit.Gram, Chicken, null, "in cubes", false),
            new RecipeIngredientLine(1m, Unit.Piece, Onion, "For the sauce", "finely chopped", false),
        ],
        [new RecipeStep("Mix the chicken thigh.", 15, true), new RecipeStep("Cook the onion.", null, false)],
        [
            new RecipeVariation(
                "Vegan",
                [new RecipeVariationChange(VariationChangeKind.Replace, 0, new RecipeIngredientLine(400m, Unit.Gram, Tofu, "Protein", "pressed", false))],
                [new RecipeVariationStep("Fry the tofu.", null, false, null, 0)]),
        ],
        contributed ?? []);

    private static StoredText Stored(string original, string translated) => new(TextHash.Of(original), translated);

    [Fact]
    public void Of_ListsEveryTextOfTheRecipe_ByKey()
    {
        var texts = RecipeTexts.Of(Satay());

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["name"] = "Chicken satay",
                ["description"] = "Sweet and spicy.",
                ["line:0:note"] = "in cubes",
                ["line:1:section"] = "For the sauce",
                ["line:1:note"] = "finely chopped",
                ["step:0"] = "Mix the chicken thigh.",
                ["step:1"] = "Cook the onion.",
                ["v:0:name"] = "Vegan",
                ["v:0:change:0:section"] = "Protein",
                ["v:0:change:0:note"] = "pressed",
                ["v:0:step:0"] = "Fry the tofu.",
            },
            texts);
    }

    [Fact]
    public void Of_BlankTexts_AreNotListed_AndSourceNamesAreNever()
    {
        var recipe = Satay() with { Description = "  " };

        var texts = RecipeTexts.Of(recipe);

        Assert.DoesNotContain("description", texts.Keys);
        Assert.DoesNotContain(texts.Values, text => text.Contains("Satay Corner", StringComparison.Ordinal));
    }

    [Fact]
    public void Of_AContributedVariation_UsesKeysWithoutAPrefix()
    {
        var variation = new RecipeVariation("Extra heat", [], [new RecipeVariationStep("Add chilli.", null, false, null, 1)]);

        Assert.Equal(
            new Dictionary<string, string> { ["name"] = "Extra heat", ["step:0"] = "Add chilli." },
            RecipeTexts.Of(variation));
    }

    [Fact]
    public void Build_EnglishRecipe_GivesADutchCopyWithTheTranslatedTextsAndNoEnglishCopy()
    {
        var own = new StoredTexts(
            TextLanguage.English,
            new Dictionary<string, StoredText>
            {
                ["name"] = Stored("Chicken satay", "Kipsaté"),
                ["line:1:section"] = Stored("For the sauce", "Voor de saus"),
                ["step:0"] = Stored("Mix the chicken thigh.", "Meng de kippendij."),
                ["v:0:name"] = Stored("Vegan", "Veganistisch"),
            });

        var translated = RecipeTranslator.Build(Satay(), own, new Dictionary<int, StoredTexts>())!;

        Assert.Null(translated.English);
        var dutch = translated.Dutch!;
        Assert.Equal("Kipsaté", dutch.Name);
        Assert.Equal("Voor de saus", dutch.Ingredients[1].Section);
        Assert.Equal("Meng de kippendij.", dutch.Steps[0].Text);
        Assert.Equal("Veganistisch", dutch.Variations[0].Name);
        // A text without a translation stays as written; what is not text stays as it is.
        Assert.Equal("Cook the onion.", dutch.Steps[1].Text);
        Assert.Equal("Sweet and spicy.", dutch.Description);
        Assert.Equal(15, dutch.Steps[0].DurationMinutes);
        Assert.Equal(Satay().Ingredients[0].Ingredient, dutch.Ingredients[0].Ingredient);
        Assert.Equal(3, dutch.Version);
    }

    [Fact]
    public void Build_ATranslationMadeFromAnOlderText_IsNotUsed()
    {
        var own = new StoredTexts(
            TextLanguage.English,
            new Dictionary<string, StoredText>
            {
                ["name"] = Stored("Chicken satay", "Kipsaté"),
                ["step:0"] = Stored("Mix the chicken.", "Meng de kip."),
            });

        var dutch = RecipeTranslator.Build(Satay(), own, new Dictionary<int, StoredTexts>())!.Dutch!;

        Assert.Equal("Kipsaté", dutch.Name);
        Assert.Equal("Mix the chicken thigh.", dutch.Steps[0].Text);
    }

    [Fact]
    public void Build_NothingTranslatedYet_ReturnsNull()
    {
        Assert.Null(RecipeTranslator.Build(Satay(), StoredTexts.None, new Dictionary<int, StoredTexts>()));
        Assert.Null(RecipeTranslator.Build(Satay(), new StoredTexts(TextLanguage.English, new Dictionary<string, StoredText>()), new Dictionary<int, StoredTexts>()));
    }

    [Fact]
    public void Build_ARecipeInNeitherLanguage_ReturnsNull()
    {
        var own = new StoredTexts(TextLanguage.Other, new Dictionary<string, StoredText> { ["name"] = Stored("Chicken satay", "ignored") });

        Assert.Null(RecipeTranslator.Build(Satay(), own, new Dictionary<int, StoredTexts>()));
    }

    [Fact]
    public void Build_ADutchContributedVariationOnAnEnglishRecipe_GetsEachLanguageItsOwnWay()
    {
        var variation = new RecipeVariation("Extra pittig", [], [new RecipeVariationStep("Voeg chili toe.", null, false, null, 1)]);
        var contributed = new ContributedVariation(5, "Bo", false, false, false, variation, []);
        var recipe = Satay([contributed]);
        var own = new StoredTexts(TextLanguage.English, new Dictionary<string, StoredText> { ["name"] = Stored("Chicken satay", "Kipsaté") });
        var theirs = new StoredTexts(
            TextLanguage.Dutch,
            new Dictionary<string, StoredText>
            {
                ["name"] = Stored("Extra pittig", "Extra spicy"),
                ["step:0"] = Stored("Voeg chili toe.", "Add chilli."),
            });

        var translated = RecipeTranslator.Build(recipe, own, new Dictionary<int, StoredTexts> { [5] = theirs })!;

        // A Dutch reader: the recipe translated, the Dutch variation as written.
        Assert.Equal("Kipsaté", translated.Dutch!.Name);
        Assert.Equal("Extra pittig", translated.Dutch.ContributedVariations[0].Variation.Name);
        // An English reader: the recipe as written, the variation translated.
        Assert.Equal("Chicken satay", translated.English!.Name);
        Assert.Equal("Extra spicy", translated.English.ContributedVariations[0].Variation.Name);
        Assert.Equal("Add chilli.", translated.English.ContributedVariations[0].Variation.Steps[0].Text);
        Assert.Equal(5, translated.English.ContributedVariations[0].Id);
    }

    [Fact]
    public void In_PicksTheCopyOfTheReadersLanguage_OrTheRecipeItself()
    {
        var own = new StoredTexts(TextLanguage.English, new Dictionary<string, StoredText> { ["name"] = Stored("Chicken satay", "Kipsaté") });
        var recipe = Satay() with { Translated = RecipeTranslator.Build(Satay(), own, new Dictionary<int, StoredTexts>()) };

        Assert.Equal("Kipsaté", recipe.In("nl").Name);
        Assert.True(recipe.IsTranslatedFor("nl"));
        Assert.Same(recipe, recipe.In("en"));
        Assert.False(recipe.IsTranslatedFor("en"));
        var untranslated = Satay();
        Assert.Same(untranslated, untranslated.In("nl"));
    }

    [Fact]
    public void TextHash_SameTextSameHash_OtherTextOtherHash()
    {
        Assert.Equal(TextHash.Of("Mix the chicken."), TextHash.Of("Mix the chicken."));
        Assert.NotEqual(TextHash.Of("Mix the chicken."), TextHash.Of("Mix the chicken"));
        Assert.Equal(16, TextHash.Of("x").Length);
    }

    [Theory]
    [InlineData("nl", "Kipsaté", "en", "Chicken satay")]
    [InlineData("en", "Chicken satay", "en", "Chicken satay")]
    [InlineData("nl", "Kipsaté", "nl", "Kipsaté")]
    public void NameIn_ShowsTheTranslatedNameOnlyWhenTheRecipeIsInTheOtherLanguage(string written, string name, string reader, string expected)
    {
        var summary = new RecipeSummary(1, name, RecipeTypes.Dinner, null, null, false, false, Language: written, TranslatedName: written == "nl" ? "Chicken satay" : "Kipsaté");
        // An English recipe has the Dutch name as translation, a Dutch recipe the English one.
        var shown = summary.NameIn(reader);

        Assert.Equal(written == reader ? name : summary.TranslatedName, shown);
        Assert.Equal(expected, shown);
    }

    [Fact]
    public void NameIn_WithoutATranslationOrALanguage_ShowsTheName()
    {
        Assert.Equal("Soup", new RecipeSummary(1, "Soup", RecipeTypes.Dinner, null, null, false, false, Language: "en").NameIn("nl"));
        Assert.Equal("Soup", new RecipeSummary(1, "Soup", RecipeTypes.Dinner, null, null, false, false, TranslatedName: "Soep").NameIn("nl"));
    }

    [Theory]
    [InlineData("nl", TextLanguage.Dutch)]
    [InlineData("EN", TextLanguage.English)]
    [InlineData("de", TextLanguage.Other)]
    [InlineData(null, TextLanguage.Other)]
    public void Parse_ReadsTheLanguageCode(string? code, TextLanguage expected)
    {
        Assert.Equal(expected, TextLanguages.Parse(code));
    }
}
