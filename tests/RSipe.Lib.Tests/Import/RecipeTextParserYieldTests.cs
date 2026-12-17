using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

// RecipeTextParser: the yield (how many people), and a title that holds it. The headings, sections and steps are in
// RecipeTextParserTests.
public sealed class RecipeTextParserYieldTests
{
    [Fact]
    public void Parse_OnlyAStepsHeading_YieldHeadingAsTheFirstLineIsTheYield()
    {
        var recipe = RecipeTextParser.Parse("Ingrediënten voor 4 personen:\n200 g pasta\nBereiding\nKook.");

        Assert.Equal("", recipe.Name);
        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal([("200 g pasta", (string?)null)], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Fact]
    public void Parse_NoHeadingsAndAYieldAsTheFirstLine_SetsTheYieldAndTheNextLineIsTheName()
    {
        var recipe = RecipeTextParser.Parse("4 personen\nPannenkoeken\n250 g bloem\nMeng alles.");

        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal("Pannenkoeken", recipe.Name);
        Assert.Equal(["250 g bloem"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng alles."], recipe.Steps);
    }

    [Theory]
    [InlineData("4 tot 6 personen", 4)]
    [InlineData("4 a 6 personen", 4)]
    [InlineData("4-6 personen", 4)]
    public void Parse_YieldRangeAsTheFirstLine_ReadsTheLowerNumber(string yieldLine, int expected)
    {
        var recipe = RecipeTextParser.Parse($"{yieldLine}\nPannenkoeken\n250 g bloem\nMeng alles.");

        Assert.Equal(expected, recipe.YieldAmount);
        Assert.Equal("Pannenkoeken", recipe.Name);
    }

    [Theory]
    [InlineData("Lasagne voor 6 personen:\n500 g gehakt\n1 ui\nBereiding:\nBak het gehakt.")]
    [InlineData("Lasagne voor 6 personen\n500 g gehakt\n1 ui\nBereiding:\nBak het gehakt.")]
    [InlineData("Lasagne voor 6 personen\n500 g gehakt\n1 ui\nBak het gehakt in de pan.")]
    [InlineData("Lasagne voor 6 personen\nIngrediënten\n500 g gehakt\n1 ui\nBereiding\nBak het gehakt.")]
    public void Parse_TitleThatHoldsAYield_KeepsTheNameAndSetsTheYield(string text)
    {
        var recipe = RecipeTextParser.Parse(text);

        Assert.StartsWith("Lasagne voor 6 personen", recipe.Name, StringComparison.Ordinal);
        Assert.Equal(6, recipe.YieldAmount);
        Assert.Equal(["500 g gehakt", "1 ui"], recipe.Ingredients.Select(line => line.Text));
    }

    [Theory]
    [InlineData("Pannenkoeken (4 personen)\n4 personen\n250 g bloem\nBereiding\nMeng alles.")]
    [InlineData("Stamppot voor 4 personen\nIngrediënten\n4 personen\n250 g bloem\nBereiding\nKook.")]
    [InlineData("Pannenkoeken (4 personen)\n4 personen\n250 g bloem\nMeng alles en bak.")]
    public void Parse_SecondYieldLine_IsLeftOutAndTheFirstYieldStays(string text)
    {
        var recipe = RecipeTextParser.Parse(text);

        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal(["250 g bloem"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_YieldLineAsTheFirstLine_IsTheYieldAndNotTheName()
    {
        var recipe = RecipeTextParser.Parse("6 personen\nIngrediënten\n200 g spaghetti\nBereiding\nKook.");

        Assert.Equal("", recipe.Name);
        Assert.Equal(6, recipe.YieldAmount);
    }

    [Theory]
    [InlineData("Aantal personen: 4", 4)]
    [InlineData("Voor 6 porties", 6)]
    [InlineData("Serves 8", 8)]
    [InlineData("4-6 personen", 4)]
    [InlineData("Serves 4–6", 4)]
    [InlineData("4 personen.", 4)]
    [InlineData("4 - 6 personen", 4)]
    [InlineData("4—6 personen", 4)]
    [InlineData("4 personen - 30 minuten", 4)]
    [InlineData("Pasta – 4 personen", 4)]
    [InlineData("Lekkere pasta – voor 4 personen", 4)]
    [InlineData("6 pers.", 6)]
    [InlineData("Voor 4 tot 6 personen", 4)]
    [InlineData("4 à 6 personen", 4)]
    [InlineData("4 to 6 servings", 4)]
    [InlineData("4 -6 personen", 4)]
    [InlineData("4- 6 personen", 4)]
    [InlineData("Serves – 4", 4)]
    [InlineData("Serves - 4", 4)]
    public void Parse_ShortLineWithANumberNextToAYieldWord_IsTheYield(string line, int expected)
    {
        var recipe = RecipeTextParser.Parse($"Soep\n{line}\nIngrediënten\n1 ui");

        Assert.Equal(expected, recipe.YieldAmount);
    }

    [Fact]
    public void Parse_IngredientLineThatMentionsPeople_StaysAnIngredientAndIsNotTheYield()
    {
        var recipe = RecipeTextParser.Parse("Pasta\nIngrediënten\n500 g pasta (voor 4 personen)\n1 ui");

        Assert.Null(recipe.YieldAmount);
        Assert.Equal(["500 g pasta (voor 4 personen)", "1 ui"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_IngredientAmongTheIngredientsThatHoldsAYieldWord_StaysAnIngredient()
    {
        var recipe = RecipeTextParser.Parse("Rijst\nIngrediënten\n1 portie rijst\n200 g bloem\nBereiding\nKook.");

        Assert.Null(recipe.YieldAmount);
        Assert.Equal(["1 portie rijst", "200 g bloem"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_YieldLineAmongTheIngredients_IsTheYield()
    {
        var recipe = RecipeTextParser.Parse("Rijst\nIngrediënten\nVoor 4 personen\n200 g rijst\nBereiding\nKook.");

        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal(["200 g rijst"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_YieldRangeWrittenWithAWordAmongTheIngredients_IsTheYield()
    {
        var recipe = RecipeTextParser.Parse("Rijst\nIngrediënten\nVoor 4 tot 6 personen\n200 g rijst\nBereiding\nKook.");

        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal(["200 g rijst"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_YieldLineWithAColonBeforeTheFirstAmountLineIsTheYield()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken\nIngrediënten voor 6 personen:\n250 g bloem\n2 eieren\nBereiding\nMeng alles.");

        Assert.Equal(6, recipe.YieldAmount);
        Assert.Equal([("250 g bloem", (string?)null), ("2 eieren", null)], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }
}
