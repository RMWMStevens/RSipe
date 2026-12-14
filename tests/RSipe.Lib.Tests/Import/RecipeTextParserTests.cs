using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

public sealed class RecipeTextParserTests
{
    [Fact]
    public void Parse_DutchTextWithHeadings_SplitsNameYieldIngredientsAndSteps()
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

        var recipe = RecipeTextParser.Parse(Text);

        Assert.Equal("Pannenkoeken", recipe.Name);
        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal(["250 g bloem", "2 eieren", "5 dl melk"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng de bloem met de eieren.", "Voeg de melk toe en bak de pannenkoeken."], recipe.Steps);
    }

    [Theory]
    [InlineData("- Voor de saus:")]
    [InlineData("☐ Voor de saus:")]
    [InlineData("• Voor de saus:")]
    [InlineData("**Voor de saus:**")]
    [InlineData("*Voor de saus:*")]
    public void Parse_SectionLineWithABullet_KeepsTheSectionWithoutIt(string sectionLine)
    {
        var recipe = RecipeTextParser.Parse($"Pasta\n\nIngrediënten\n- 200 g pasta\n{sectionLine}\n- 2 tomaten\n\nBereiding\n1. Kook.");

        Assert.Equal([("200 g pasta", (string?)null), ("2 tomaten", "Voor de saus")], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Theory]
    [InlineData("•")]
    [InlineData("▢")]
    [InlineData("*")]
    [InlineData("☐")]
    [InlineData("-")]
    public void Parse_LineWithOnlyABulletAmongTheIngredients_IsLeftOut(string bullet)
    {
        var recipe = RecipeTextParser.Parse($"Soep\nIngredients\n{bullet}\n200 g bloem\nMethod\nStir.");

        Assert.Equal(["200 g bloem"], recipe.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_NumberedStepsWithoutHeadings_AreSteps_AndADecimalAmountIsNot()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken\n250 g bloem\n1.5 dl melk\n1. Meng alles.\n2) Bak in een hete pan.\nStap 3: Serveer.");

        Assert.Equal(["250 g bloem", "1.5 dl melk"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng alles.", "Bak in een hete pan.", "Serveer."], recipe.Steps);
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_ReadsTheLinesThatStartWithAnAmountBeforeItAsIngredients()
    {
        var recipe = RecipeTextParser.Parse("Kippensoep\nEen lekkere soep.\n1 kip\n2 wortels\n1 ui\nBereiding\nKook alles 2 uur.");

        Assert.Equal("Kippensoep", recipe.Name);
        Assert.Equal("Een lekkere soep.", recipe.Description);
        Assert.Equal(["1 kip", "2 wortels", "1 ui"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Kook alles 2 uur."], recipe.Steps);
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_ReadsLinesWithoutAnAmountAfterAnIngredientAsIngredients()
    {
        var recipe = RecipeTextParser.Parse("Soep\n1 ui\n2 wortels\nzout en peper\n1 l bouillon\nBereiding\nSnijd de ui.");

        Assert.Equal(["1 ui", "2 wortels", "zout en peper", "1 l bouillon"], recipe.Ingredients.Select(line => line.Text));
        Assert.Null(recipe.Description);
        Assert.Equal(["Snijd de ui."], recipe.Steps);
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_KeepsAnIngredientWithAYieldWord()
    {
        var recipe = RecipeTextParser.Parse("Rijstschotel\n200 g kip\n1 portie rijst\n2 eieren\nBereiding\nKook alles.");

        Assert.Equal(["200 g kip", "1 portie rijst", "2 eieren"], recipe.Ingredients.Select(line => line.Text));
        Assert.Null(recipe.YieldAmount);
    }

    [Fact]
    public void Parse_OnlyAnIngredientsHeading_ReadsNumberedLinesAfterTheListAsSteps()
    {
        var recipe = RecipeTextParser.Parse("Pasta\nIngrediënten\n200 g pasta\n2 el olie\n1. Kook de pasta.\n2. Bak de ui in de olie.");

        Assert.Equal(["200 g pasta", "2 el olie"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Kook de pasta.", "Bak de ui in de olie."], recipe.Steps);
    }

    [Fact]
    public void Parse_OnlyAnIngredientsHeading_ReadsSentencesAfterTheListAsSteps()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken\nIngrediënten:\n- 250 g bloem\n- 3 eieren\n- zout en peper\n\nMeng de bloem met de eieren tot een glad beslag.\nBak de pannenkoeken in een hete pan.\nTip");

        Assert.Equal(["250 g bloem", "3 eieren", "zout en peper"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng de bloem met de eieren tot een glad beslag.", "Bak de pannenkoeken in een hete pan.", "Tip"], recipe.Steps);
    }

    [Fact]
    public void Parse_OnlyAnIngredientsHeading_SentenceBeforeLaterIngredientsIsAnIngredient()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken\nIngrediënten\n250 g bloem\nZout en peper naar smaak.\n2 eieren\n500 ml melk");

        Assert.Equal(["250 g bloem", "Zout en peper naar smaak.", "2 eieren", "500 ml melk"], recipe.Ingredients.Select(line => line.Text));
        Assert.Empty(recipe.Steps);
    }

    [Fact]
    public void Parse_BulletWithoutASpaceBeforeADigit_IsAListItem()
    {
        var withHeadings = RecipeTextParser.Parse("Soep\nIngrediënten\n-200 g bloem\n-2 eieren\nBereiding\nKook.");
        var withoutHeadings = RecipeTextParser.Parse("Soep\n-200 g bloem\n-2 eieren\nKook.");

        Assert.Equal(["200 g bloem", "2 eieren"], withHeadings.Ingredients.Select(line => line.Text));
        Assert.Equal(["200 g bloem", "2 eieren"], withoutHeadings.Ingredients.Select(line => line.Text));
    }

    [Fact]
    public void Parse_StepNumberOnItsOwnLineAmongTheIngredients_IsLeftOut()
    {
        var recipe = RecipeTextParser.Parse("Soep\nIngredients\n1.\n200 g lentils\nStap 3:\nMethod\nCook.");

        Assert.Equal(["200 g lentils"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Cook."], recipe.Steps);
    }

    [Fact]
    public void Parse_StepNumberOnItsOwnLine_IsLeftOut()
    {
        var withHeadings = RecipeTextParser.Parse("Soep\nBereiding\n1.\nMeng alles\n2)\nBak\nStap 3:\nServeer");
        var withoutHeadings = RecipeTextParser.Parse("Soep\n200 g bloem\n1\nMeng alles\n2\nBak");

        Assert.Equal(["Meng alles", "Bak", "Serveer"], withHeadings.Steps);
        Assert.Equal(["200 g bloem"], withoutHeadings.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng alles", "Bak"], withoutHeadings.Steps);
    }

    [Fact]
    public void Parse_EnglishTextWithMarkdownHeadingsAndSections_KeepsTheSectionOfEachLine()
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

        var recipe = RecipeTextParser.Parse(Text);

        Assert.Equal("Banana bread", recipe.Name);
        Assert.Equal(6, recipe.YieldAmount);
        Assert.Equal(
            [("2 cups flour", "Dry"), ("1 tsp baking soda", "Dry"), ("3 ripe bananas", "Wet"), ("1/2 cup butter", "Wet")],
            recipe.Ingredients.Select(line => (line.Text, line.Section)));
        Assert.Equal(["Mash the bananas.", "Bake at 350°F for 60 minutes."], recipe.Steps);
    }

    [Theory]
    [InlineData("Ingrediënten:")]
    [InlineData("INGREDIENTEN")]
    [InlineData("**Ingredients**")]
    [InlineData("Benodigdheden")]
    [InlineData("You will need:")]
    [InlineData("Wat heb je nodig:")]
    public void Parse_IngredientHeadingInSeveralWritings_IsRecognised(string heading)
    {
        var recipe = RecipeTextParser.Parse($"Soep\n{heading}\n1 ui\nWerkwijze\nKook de ui.");

        Assert.Equal(["1 ui"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Kook de ui."], recipe.Steps);
    }

    [Fact]
    public void Parse_IntroLineAfterTheStepsHeading_StaysAStep()
    {
        var recipe = RecipeTextParser.Parse("Victoria sponge\nIngredients\n200 g butter\n4 eggs\nMethod\nYou will need:\n2 x 20cm sandwich tins\n1. Heat the oven.\n2. Bake for 20 minutes.");

        Assert.Equal(["200 g butter", "4 eggs"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["You will need:", "2 x 20cm sandwich tins", "Heat the oven.", "Bake for 20 minutes."], recipe.Steps);
    }

    [Theory]
    [InlineData("250 g bloem\n3 eieren\n500 ml melk\nBereiding\nMeng alles.")]
    [InlineData("- 250 g bloem\n- 3 eieren\n- 500 ml melk\nBereiding\nMeng alles.")]
    public void Parse_OnlyAStepsHeadingAndNoTitle_KeepsTheFirstIngredient(string text)
    {
        var recipe = RecipeTextParser.Parse(text);

        Assert.Equal("", recipe.Name);
        Assert.Equal(["250 g bloem", "3 eieren", "500 ml melk"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Meng alles."], recipe.Steps);
    }

    [Theory]
    [InlineData("# Pasta carbonara\n200 g spaghetti\n2 eieren\n## Bereiding\nKook de pasta.")]
    [InlineData("Pasta carbonara:\n200 g spaghetti\n2 eieren\nBereiding:\nKook de pasta.")]
    public void Parse_OnlyAStepsHeading_TitleWithAMarkOrColonIsTheName(string text)
    {
        var recipe = RecipeTextParser.Parse(text);

        Assert.Equal("Pasta carbonara", recipe.Name);
        Assert.Equal([("200 g spaghetti", (string?)null), ("2 eieren", null)], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_YieldHeadingAsTheFirstLineIsTheYield()
    {
        var recipe = RecipeTextParser.Parse("Ingrediënten voor 4 personen:\n200 g pasta\nBereiding\nKook.");

        Assert.Equal("", recipe.Name);
        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal([("200 g pasta", (string?)null)], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Fact]
    public void Parse_NoHeadingsAndANameWithAColon_DropsTheColon()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken:\n250 g bloem\n2 eieren\nMeng alles en bak.");

        Assert.Equal("Pannenkoeken", recipe.Name);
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
    [InlineData("Bereiden")]
    [InlineData("Preparation")]
    public void Parse_StepHeadingInSeveralWritings_IsRecognised(string heading)
    {
        var recipe = RecipeTextParser.Parse($"Soep\nIngrediënten\n1 ui\n{heading}\nKook de ui.");

        Assert.Equal(["1 ui"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Kook de ui."], recipe.Steps);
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

        var recipe = RecipeTextParser.Parse(Text);

        Assert.Equal("Linzensoep", recipe.Name);
        Assert.Equal(2, recipe.YieldAmount);
        Assert.Equal(["200 g rode linzen", "1 ui", "½ tl kurkuma"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(2, recipe.Steps.Count);
    }

    [Fact]
    public void Parse_TextAfterTheNameBeforeAHeading_IsTheDescription()
    {
        var recipe = RecipeTextParser.Parse("Stoofpot\nSlow and cosy.\nIngredients\n1 onion\nMethod\nCook.");

        Assert.Equal("Slow and cosy.", recipe.Description);
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_StillSplits()
    {
        var recipe = RecipeTextParser.Parse("Toast\nBereiding\nRoosteren.");

        Assert.Equal("Toast", recipe.Name);
        Assert.Empty(recipe.Ingredients);
        Assert.Equal(["Roosteren."], recipe.Steps);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n \n")]
    public void Parse_EmptyText_GivesAnEmptyRecipe(string text)
    {
        var recipe = RecipeTextParser.Parse(text);

        Assert.Equal("", recipe.Name);
        Assert.Empty(recipe.Ingredients);
        Assert.Empty(recipe.Steps);
    }

    [Fact]
    public void Parse_AStepThatStartsWithANumberWithoutAMark_IsKept()
    {
        var recipe = RecipeTextParser.Parse("Rijst\nBereiding\n10 minuten koken.\n2) Laat rusten.");

        Assert.Equal(["10 minuten koken.", "Laat rusten."], recipe.Steps);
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
    public void Parse_OnlyAStepsHeading_ReadsASectionLineBetweenTheIngredientsAsASection()
    {
        var recipe = RecipeTextParser.Parse("Lasagne\n500 g gehakt\n1 ui\nVoor de saus:\n2 el boter\nBereiding\nBak het gehakt.");

        Assert.Equal([("500 g gehakt", (string?)null), ("1 ui", null), ("2 el boter", "Voor de saus")], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Fact]
    public void Parse_OnlyAStepsHeading_YieldLineWithAColonBeforeTheFirstAmountLineIsTheYield()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken\nIngrediënten voor 6 personen:\n250 g bloem\n2 eieren\nBereiding\nMeng alles.");

        Assert.Equal(6, recipe.YieldAmount);
        Assert.Equal([("250 g bloem", (string?)null), ("2 eieren", null)], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Theory]
    [InlineData("Saus:")]
    [InlineData("- Saus:")]
    public void Parse_OnlyAStepsHeading_ReadsASectionLineBeforeTheFirstAmountLineAsASection(string sectionLine)
    {
        var recipe = RecipeTextParser.Parse($"Lasagne\nVoor 4 personen\n{sectionLine}\n500 g gehakt\n1 ui\nBechamel:\n50 g boter\nBereiding\nBak het gehakt.");

        Assert.Null(recipe.Description);
        Assert.Equal(4, recipe.YieldAmount);
        Assert.Equal([("500 g gehakt", (string?)"Saus"), ("1 ui", "Saus"), ("50 g boter", "Bechamel")], recipe.Ingredients.Select(line => (line.Text, line.Section)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("- ")]
    public void Parse_OnlyAnIngredientsHeading_ShortAmountLineWithAFullStopStaysAnIngredient(string bullet)
    {
        var recipe = RecipeTextParser.Parse($"Ei\nIngrediënten\n{bullet}200 g flour\n{bullet}Salt and pepper to taste.\n{bullet}2 eggs.\nMix everything together.");

        Assert.Equal(["200 g flour", "Salt and pepper to taste.", "2 eggs."], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(["Mix everything together."], recipe.Steps);
    }

    [Fact]
    public void Parse_OnlyAnIngredientsHeading_StepsThatStartWithANumberDoNotKeepEarlierSentencesAsIngredients()
    {
        var recipe = RecipeTextParser.Parse("Pannenkoeken\nIngrediënten\n250 g bloem\n2 eieren\n500 ml melk\nMeng de bloem met de eieren en de melk.\n30 minuten laten rusten.\nBak de pannenkoeken in een hete pan.");

        Assert.Equal(["250 g bloem", "2 eieren", "500 ml melk"], recipe.Ingredients.Select(line => line.Text));
        Assert.Equal(3, recipe.Steps.Count);
    }

    [Fact]
    public void Parse_NestedBullets_AreAllRemoved()
    {
        var recipe = RecipeTextParser.Parse("Soep\nIngrediënten\n- • 1 ui");

        Assert.Equal(["1 ui"], recipe.Ingredients.Select(line => line.Text));
    }
}
