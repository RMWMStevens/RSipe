using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

public sealed class RecipeTextParserTests
{
    [Fact]
    public void Parse_DutchTextWithHeadings()
    {
        const string Text = """
            Pannenkoeken
            4 personen

            Ingrediënten
            - 250 g bloem
            - 2 eieren
            - 5 dl melk

            Bereiding
            1. Meng de bloem met de eieren.
            2. Voeg de melk toe en bak de pannenkoeken.
            """;

        var parsed = RecipeTextParser.Parse(Text);

        Assert.True(parsed.HasHeadings);
        Assert.Equal("Pannenkoeken", parsed.Recipe.Name);
        Assert.Equal(4, parsed.Recipe.YieldAmount);
        Assert.Equal(["250 g bloem", "2 eieren", "5 dl melk"], parsed.Recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng de bloem met de eieren.", "Voeg de melk toe en bak de pannenkoeken."], parsed.Recipe.Steps);
    }

    [Fact]
    public void Parse_EnglishTextWithMarkdownHeadingsAndSections()
    {
        const string Text = """
            # Banana bread
            Serves 6

            ## Ingredients
            Dry:
            * 2 cups flour
            * 1 tsp baking soda
            Wet:
            * 3 ripe bananas
            * 1/2 cup butter

            ## Method
            Step 1: Mash the bananas.
            Step 2: Bake at 350°F for 60 minutes.
            """;

        var parsed = RecipeTextParser.Parse(Text);

        Assert.Equal("Banana bread", parsed.Recipe.Name);
        Assert.Equal(6, parsed.Recipe.YieldAmount);
        Assert.Equal(
            [("2 cups flour", "Dry"), ("1 tsp baking soda", "Dry"), ("3 ripe bananas", "Wet"), ("1/2 cup butter", "Wet")],
            parsed.Recipe.Ingredients.Select(line => (line.Text, line.Section)));
        Assert.Equal(["Mash the bananas.", "Bake at 350°F for 60 minutes."], parsed.Recipe.Steps);
    }

    [Theory]
    [InlineData("Ingrediënten:")]
    [InlineData("INGREDIENTEN")]
    [InlineData("**Ingredients**")]
    [InlineData("Benodigdheden")]
    public void Parse_AcceptsTheIngredientHeadingsInSeveralWritings(string heading)
    {
        var parsed = RecipeTextParser.Parse($"Soep\n{heading}\n1 ui\nWerkwijze\nKook de ui.");

        Assert.True(parsed.HasHeadings);
        Assert.Equal(["1 ui"], parsed.Recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Kook de ui."], parsed.Recipe.Steps);
    }

    [Fact]
    public void Parse_KeepStyleNoteWithoutHeadings_SplitsOnTheFirstCharacterOfEachLine()
    {
        const string Text = """
            Linzensoep
            2 personen
            200 g rode linzen
            1 ui
            ½ tl kurkuma
            Fruit de ui in olie.
            Voeg de linzen en 1 liter water toe en kook 20 minuten.
            """;

        var parsed = RecipeTextParser.Parse(Text);

        Assert.False(parsed.HasHeadings);
        Assert.Equal("Linzensoep", parsed.Recipe.Name);
        Assert.Equal(2, parsed.Recipe.YieldAmount);
        Assert.Equal(["200 g rode linzen", "1 ui", "½ tl kurkuma"], parsed.Recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(2, parsed.Recipe.Steps.Count);
    }

    [Fact]
    public void Parse_TextAfterTheNameBeforeAHeadingIsTheDescription()
    {
        var parsed = RecipeTextParser.Parse("Stoofpot\nSlow and cosy.\nIngredients\n1 onion\nMethod\nCook.");

        Assert.Equal("Slow and cosy.", parsed.Recipe.Description);
    }

    [Fact]
    public void Parse_ARecipeWithOnlyAStepsHeadingStillSplits()
    {
        var parsed = RecipeTextParser.Parse("Toast\nBereiding\nRoosteren.");

        Assert.True(parsed.HasHeadings);
        Assert.Equal("Toast", parsed.Recipe.Name);
        Assert.Empty(parsed.Recipe.Ingredients);
        Assert.Equal(["Roosteren."], parsed.Recipe.Steps);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n \n")]
    public void Parse_EmptyTextGivesAnEmptyRecipe(string text)
    {
        var parsed = RecipeTextParser.Parse(text);

        Assert.Equal("", parsed.Recipe.Name);
        Assert.Empty(parsed.Recipe.Ingredients);
        Assert.Empty(parsed.Recipe.Steps);
    }

    [Fact]
    public void Parse_AStepThatStartsWithANumberWithoutAMarkIsKept()
    {
        var parsed = RecipeTextParser.Parse("Rijst\nBereiding\n10 minuten koken.\n2) Laat rusten.");

        Assert.Equal(["10 minuten koken.", "Laat rusten."], parsed.Recipe.Steps);
    }
}
