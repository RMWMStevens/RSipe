using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

// The pages are synthetic: each test shapes its JSON-LD the way one kind of site writes it.
public sealed class RecipeJsonLdTests
{
    private const string Link = "https://www.example.com/recipes/satay";

    private static string Page(string json) =>
        $"<html><head><title>x</title><script type=\"application/ld+json\">{json}</script></head><body>nothing</body></html>";

    private static ImportedRecipe Read(string json)
    {
        Assert.True(RecipeJsonLd.TryRead(Page(json), Link, out var recipe));
        return recipe;
    }

    [Fact]
    public void TryRead_StepAndDescriptionWithBlockTags_KeepASpaceBetweenTheParts()
    {
        var recipe = Read("""
            {"@type":"Recipe","name":"Soep","description":"<p>Intro.</p><p>More.</p>",
             "recipeIngredient":["1 ui"],
             "recipeInstructions":[{"@type":"HowToStep","text":"Add flour.<br>Stir."}]}
            """);

        Assert.Equal("Intro. More.", recipe.Description);
        Assert.Equal(["Add flour. Stir."], recipe.Steps);
    }

    [Fact]
    public void TryRead_TextWithDivHeadingAndTableTags_KeepASpaceBetweenTheParts()
    {
        var recipe = Read("""
            {"@type":"Recipe","name":"Soep","description":"<h2>Intro</h2><div>Quick.</div><table><tr><td>Easy</td><td>Warm</td></tr></table><span>one</span><span>word</span>",
             "recipeIngredient":["1 ui"],
             "recipeInstructions":[{"@type":"HowToStep","text":"<div>Add flour.</div><div>Stir.</div>"}]}
            """);

        Assert.Equal("Intro Quick. Easy Warm oneword", recipe.Description);
        Assert.Equal(["Add flour. Stir."], recipe.Steps);
    }

    [Fact]
    public void TryRead_RecipeAsAnObject_ReadsEveryField()
    {
        var recipe = Read("""
            {"@context":"https://schema.org","@type":"Recipe","name":"Chicken &amp; rice","description":"A <b>quick</b> dinner.",
             "recipeYield":"4 servings","totalTime":"PT1H15M",
             "publisher":{"@type":"Organization","name":"Example Kitchen"},
             "recipeIngredient":["600 g chicken","1 cup rice"],
             "recipeInstructions":"Cook the chicken.\nAdd the rice."}
            """);

        Assert.Equal("Chicken & rice", recipe.Name);
        Assert.Equal("A quick dinner.", recipe.Description);
        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal(75, recipe.ReadyInMinutes);
        Assert.Equal("Example Kitchen", recipe.SourceName);
        Assert.Equal(Link, recipe.SourceLink);
        Assert.Equal(["600 g chicken", "1 cup rice"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Cook the chicken.", "Add the rice."], recipe.Steps);
    }

    [Fact]
    public void TryRead_RecipeInsideAGraph_FindsItAndTheNamedPublisherByReference()
    {
        var recipe = Read("""
            {"@context":"https://schema.org","@graph":[
              {"@type":"WebSite","@id":"https://x.nl/#site","name":"Lekker Koken"},
              {"@type":"WebPage","name":"A page"},
              {"@type":["Recipe","Thing"],"name":"Soep","publisher":{"@id":"https://x.nl/#site"},
               "recipeIngredient":["1 ui"],"recipeInstructions":[{"@type":"HowToStep","text":"Snijd de ui."}]}]}
            """);

        Assert.Equal("Soep", recipe.Name);
        Assert.Equal("Lekker Koken", recipe.SourceName);
        Assert.Equal(["Snijd de ui."], recipe.Steps);
    }

    [Fact]
    public void TryRead_LongRunOfOpeningAngleBracketsInAValue_FinishesFast()
    {
        // The run sits in a JSON string, so the tag cleaning of the text has to walk all of it. The
        // text is long and the limit wide, so a busy PC cannot fail the fast code, while the slow
        // code (one search per '<') takes far over the limit.
        var page = Page("{\"@type\":\"Recipe\",\"name\":\"" + new string('<', 2_000_000) + "\",\"recipeIngredient\":[\"1 ui\"]}");
        var watch = System.Diagnostics.Stopwatch.StartNew();

        var found = RecipeJsonLd.TryRead(page, Link, out var recipe);

        Assert.True(found);
        Assert.Equal(["1 ui"], recipe.Ingredients.Select(line => line.Text));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
    }

    [Fact]
    public void TryRead_RecipeInATopLevelArray_ReadsIt()
    {
        var recipe = Read("""[{"@type":"BreadcrumbList"},{"@type":"Recipe","name":"Brood","recipeIngredient":"500 g bloem\n10 g zout"}]""");

        Assert.Equal("Brood", recipe.Name);
        Assert.Equal(["500 g bloem", "10 g zout"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void TryRead_StepsAsSections_PutTheSectionNameBeforeItsFirstStep()
    {
        var recipe = Read("""
            {"@type":"Recipe","name":"Taart","recipeIngredient":["1 ei"],
             "recipeInstructions":[
               {"@type":"HowToSection","name":"Bodem","itemListElement":[{"@type":"HowToStep","text":"Meng."},{"@type":"HowToStep","text":"Bak."}]},
               {"@type":"HowToSection","name":"Vulling","itemListElement":[{"@type":"HowToStep","name":"Klop het ei."}]}]}
            """);

        Assert.Equal(["Bodem: Meng.", "Bak.", "Vulling: Klop het ei."], recipe.Steps);
    }

    [Theory]
    [InlineData("\"recipeYield\":4", 4)]
    [InlineData("\"recipeYield\":\"6\"", 6)]
    [InlineData("\"recipeYield\":[\"8\",\"8 pieces\"]", 8)]
    [InlineData("\"recipeYield\":[\"Makes about 12 cookies\"]", 12)]
    [InlineData("\"recipeYield\":\"many\"", null)]
    [InlineData("\"recipeYield\":0", null)]
    public void TryRead_YieldAsTextNumberOrList_ReadsTheNumber(string yield, int? expected)
    {
        var recipe = Read("{\"@type\":\"Recipe\",\"name\":\"X\"," + yield + ",\"recipeIngredient\":[\"1 ui\"]}");

        Assert.Equal(expected, recipe.YieldAmount);
    }

    [Theory]
    [InlineData("PT45M", 45)]
    [InlineData("PT1H30M", 90)]
    [InlineData("P0DT2H", 120)]
    [InlineData("PT90M", 90)]
    [InlineData("P1DT1H", 1500)]
    public void TryDuration_IsoDuration_ReturnsMinutes(string text, int minutes)
    {
        Assert.True(RecipeJsonLd.TryDuration(text, out var read));
        Assert.Equal(minutes, read);
    }

    [Theory]
    [InlineData("")]
    [InlineData("45 minutes")]
    [InlineData("PT")]
    [InlineData("PTxM")]
    [InlineData("P426089W")]
    public void TryDuration_RefusesOtherText(string text)
    {
        Assert.False(RecipeJsonLd.TryDuration(text, out _));
    }

    [Fact]
    public void TryRead_NoTotalTime_AddsPrepAndCook()
    {
        var recipe = Read("""{"@type":"Recipe","name":"X","prepTime":"PT15M","cookTime":"PT30M","recipeIngredient":["1 ui"]}""");

        Assert.Equal(45, recipe.ReadyInMinutes);
    }

    [Fact]
    public void TryRead_NoPublisher_UsesTheHostWithoutWww()
    {
        var recipe = Read("""{"@type":"Recipe","name":"X","recipeIngredient":["1 ui"]}""");

        Assert.Equal("example.com", recipe.SourceName);
    }

    [Fact]
    public void TryRead_OnlyTheTextIsRead_NoImageEndsUpInTheRecipe()
    {
        var recipe = Read("""{"@type":"Recipe","name":"X","image":["https://cdn.example.com/a.jpg"],"recipeIngredient":["1 ui"]}""");

        Assert.DoesNotContain("jpg", recipe.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TryRead_SecondScriptBlockHoldsTheRecipe_AndABrokenBlockIsSkipped()
    {
        var html = "<script type=\"application/ld+json\">{ not json</script>"
            + "<script>var a = 1;</script>"
            + "<script type=\"application/ld+json\">{\"@type\":\"Recipe\",\"name\":\"Late\",\"recipeIngredient\":[\"1 ui\"]}</script>";

        Assert.True(RecipeJsonLd.TryRead(html, Link, out var recipe));
        Assert.Equal("Late", recipe.Name);
    }

    // Half of a surrogate pair is valid JSON, and reading that string throws. The next block still counts.
    [Theory]
    [InlineData("{\"@type\":\"Recipe\",\"name\":\"\\ud800\",\"recipeIngredient\":[\"1 ui\"]}")]
    [InlineData("{\"@type\":\"Recipe\",\"name\":\"X\",\"recipeIngredient\":[\"\\ud800\"]}")]
    [InlineData("{\"@type\":\"\\ud800\"}")]
    public void TryRead_ABrokenCharacterEscape_GivesNoRecipe_AndALaterBlockCounts(string broken)
    {
        var alone = Page(broken);
        var followed = alone + Page("""{"@type":"Recipe","name":"Late","recipeIngredient":["1 ui"]}""");

        Assert.False(RecipeJsonLd.TryRead(alone, Link, out _));
        Assert.True(RecipeJsonLd.TryRead(followed, Link, out var recipe));
        Assert.Equal("Late", recipe.Name);
    }

    [Theory]
    [InlineData("<html><body>no data</body></html>")]
    [InlineData("<script type=\"application/ld+json\">{\"@type\":\"Article\",\"name\":\"News\"}</script>")]
    [InlineData("<script type=\"application/ld+json\">{\"@type\":\"Recipe\",\"name\":\"Empty\"}</script>")]
    public void TryRead_NoRecipeWithAnIngredientOrAStep_ReturnsFalse(string html)
    {
        Assert.False(RecipeJsonLd.TryRead(html, Link, out _));
    }

    [Fact]
    public void TryRead_ControlCharactersInAString_StillReadsTheRecipe()
    {
        var recipe = Read("{\"@type\":\"Recipe\",\"name\":\"Line\nbreak\",\"recipeIngredient\":[\"1 ui\"]}");

        Assert.Equal("Line break", recipe.Name);
    }

    [Theory]
    [InlineData("\"inLanguage\":\"nl-NL\"", "nl")]
    [InlineData("\"inLanguage\":\"en\"", "en")]
    [InlineData("\"inLanguage\":[\"de\",\"en-GB\"]", "en")]
    [InlineData("\"inLanguage\":{\"@type\":\"Language\",\"name\":\"Dutch\"}", "nl")]
    [InlineData("\"inLanguage\":{\"@type\":\"Language\",\"name\":\"Nederlands\",\"alternateName\":\"nl\"}", "nl")]
    [InlineData("\"inLanguage\":\"de\"", null)]
    [InlineData("\"inLanguage\":7", null)]
    [InlineData("\"name\":\"Soep\"", null)]
    public void TryRead_InLanguage_GivesTheAppsCodeOrNull(string property, string? expected)
    {
        var recipe = Read($$"""{"@type":"Recipe",{{property}},"recipeIngredient":["1 ui"]}""");

        Assert.Equal(expected, recipe.Language);
    }
}
