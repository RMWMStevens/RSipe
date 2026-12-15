using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class VariationTextTests
{
    private static readonly IngredientName Chicken = new(1, "kip", null, "chicken", null);
    private static readonly IngredientName Onion = new(2, "ui", "uien", "onion", "onions");
    private static readonly IngredientName RedOnion = new(3, "rode ui", "rode uien", "red onion", "red onions");
    private static readonly IngredientName Salt = new(4, "zout", null, "salt", null);
    private static readonly IngredientName Rice = new(5, "rijst", null, "rice", null);
    private static readonly IngredientName Thigh = new(6, "kippendij", "kippendijen", "chicken thigh", "chicken thighs");
    private static readonly IngredientName Lime = new(7, "limoen", "limoenen", "lime", "limes");
    private static readonly IngredientName Tofu = new(8, "tofu", null, "tofu", null);

    private static RecipeIngredientLine Line(IngredientName ingredient, string? section = null) => new(1, Unit.Piece, ingredient, section, null, false);

    private static RecipeVariationChange Replace(int from, IngredientName to) => new(VariationChangeKind.Replace, from, Line(to));

    private static RecipeVariationChange LeaveOut(int from) => new(VariationChangeKind.LeaveOut, from, null);

    // The recipe has one step, with this text. Returns the step as variation 1 reads it, or null when it is gone.
    private static AppliedStep? Read(string text, IngredientName[] ingredients, RecipeVariationChange[] changes, string language = "en")
    {
        var recipe = Recipe(ingredients, [new RecipeStep(text, null, false)], new RecipeVariation("Variation", changes, []));
        return RecipeVariations.Apply(recipe, 1, language).Steps.SingleOrDefault();
    }

    private static RecipeDetails Recipe(IngredientName[] ingredients, RecipeStep[] steps, params RecipeVariation[] variations) => new(
        1, "Test", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, false, true, "Cook", 1,
        [.. ingredients.Select(ingredient => Line(ingredient))], steps, variations, []);

    [Fact]
    public void Apply_SwappedPluralName_TakesTheSingularWhenTheNewOneHasNoPlural()
    {
        var step = Read("Cut the chicken thighs.", [Thigh], [Replace(0, Tofu)]);

        Assert.Equal("Cut the tofu.", step!.Step.Text);
        Assert.False(step.OwnStep);
        var swap = Assert.Single(step.Swaps);
        Assert.Equal("tofu", step.Step.Text.Substring(swap.Start, swap.Length));
        Assert.Equal("chicken thighs", swap.InsteadOf);
    }

    [Fact]
    public void Apply_SwappedShortWord_TakesTheNewNameInTheAppLanguage()
    {
        var butter = new IngredientName(9, "roomboter", null, "butter", null, ShortNames: "boter");

        var step = Read("Smelt de boter in de pan.", [butter], [Replace(0, Lime)], "nl");

        Assert.Equal("Smelt de limoen in de pan.", step!.Step.Text);
    }

    [Fact]
    public void Apply_SwappedDutchPluralName_TakesTheDutchPluralOfTheNewOne()
    {
        var step = Read("Snijd de uien fijn.", [Onion], [Replace(0, Lime)], "nl");

        Assert.Equal("Snijd de limoenen fijn.", step!.Step.Text);
        Assert.Equal("uien", Assert.Single(step.Swaps).InsteadOf);
    }

    [Fact]
    public void Apply_SwappedNameInTheOtherLanguage_StaysInThatLanguage()
    {
        var step = Read("Cut the onions.", [Onion], [Replace(0, Lime)], "nl");

        Assert.Equal("Cut the limes.", step!.Step.Text);
    }

    [Theory]
    [InlineData("nl", "Pak de limoen.")]
    [InlineData("en", "Pak de lime.")]
    public void Apply_SwappedNameThatIsTheSameInBothLanguages_FollowsTheAppLanguage(string language, string expected)
    {
        var step = Read("Pak de tofu.", [Tofu], [Replace(0, Lime)], language);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Fact]
    public void Apply_SwappedNameAtTheStartOfASentence_KeepsItsCapital()
    {
        var step = Read("Onions go in last.", [Onion], [Replace(0, Lime)]);

        Assert.Equal("Limes go in last.", step!.Step.Text);
    }

    [Fact]
    public void Apply_SwappedNameInsideALongerName_LeavesTheLongerNameAlone()
    {
        var step = Read("Cut the red onion and the onion.", [RedOnion, Onion], [Replace(1, Lime)]);

        Assert.Equal("Cut the red onion and the lime.", step!.Step.Text);
    }

    [Fact]
    public void Apply_SwappedTwoMentions_GiveTwoSwapsAtTheirPlaces()
    {
        var step = Read("Fry the onion, then add the onion again.", [Onion], [Replace(0, Lime)]);

        Assert.Equal("Fry the lime, then add the lime again.", step!.Step.Text);
        Assert.Equal([8, 27], step.Swaps.Select(swap => swap.Start));
        Assert.All(step.Swaps, swap => Assert.Equal("onion", swap.InsteadOf));
    }

    [Fact]
    public void Apply_SwappedIngredientThatAnotherLineStillHas_StaysAsWritten()
    {
        var recipe = Recipe(
            [Onion, Onion, Salt],
            [new RecipeStep("Fry the onion.", null, false)],
            new RecipeVariation("Variation", [Replace(0, Lime)], []));

        var step = RecipeVariations.Apply(recipe, 1, "en").Steps.Single();

        Assert.Equal("Fry the onion.", step.Step.Text);
        Assert.Empty(step.Swaps);
    }

    [Theory]
    [InlineData("Cook the rice with the onion and the salt.", "Cook the rice with the salt.")]
    [InlineData("Fry the chicken, the onion and the salt.", "Fry the chicken and the salt.")]
    [InlineData("Fry the onion, the chicken and the salt.", "Fry the chicken and the salt.")]
    [InlineData("Fry the chicken and the onion.", "Fry the chicken.")]
    [InlineData("Add salt and onion to the rice.", "Add salt to the rice.")]
    [InlineData("Fry the chicken, the rice and the onion.", "Fry the chicken, the rice.")]
    public void Apply_LeftOutNameInAList_GoesWithItsArticleAndOneSeparator(string text, string expected)
    {
        var step = Read(text, [Rice, Onion, Salt, Chicken], [LeaveOut(1)]);

        Assert.Equal(expected, step!.Step.Text);
        Assert.Empty(step.Swaps);
    }

    [Fact]
    public void Apply_LeftOutTwoNamesInOneList_GoTogether()
    {
        var step = Read("Fry the chicken, the onion and the salt.", [Chicken, Onion, Salt], [LeaveOut(1), LeaveOut(2)]);

        Assert.Equal("Fry the chicken.", step!.Step.Text);
    }

    [Fact]
    public void Apply_LeftOutTheFirstTwoNamesOfAList_LeaveTheLast()
    {
        var step = Read("Fry the onion, the salt and the chicken.", [Chicken, Onion, Salt], [LeaveOut(1), LeaveOut(2)]);

        Assert.Equal("Fry the chicken.", step!.Step.Text);
    }

    [Theory]
    [InlineData("Add the rice, the onion, and the salt.", "Add the rice, the onion.")]
    [InlineData("Add the onion, and the salt.", "Add the onion.")]
    public void Apply_LeftOutLastNameAfterACommaAndAJoiner_TakesTheCommaToo(string text, string expected)
    {
        var step = Read(text, [Rice, Onion, Salt, Chicken], [LeaveOut(2)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Theory]
    [InlineData("Mix the rice, the onion, and the lime.", "Mix the lime.")]
    [InlineData("Add rice, and lime.", "Add lime.")]
    [InlineData("The rice, the onion, and the lime.", "The lime.")]
    public void Apply_LeftOutFirstNamesBeforeACommaAndAJoiner_TakeTheCommaAndTheJoiner(string text, string expected)
    {
        var step = Read(text, [Rice, Onion, Lime], [LeaveOut(0), LeaveOut(1)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Theory]
    [InlineData("Stir.\nThe onion... then serve.", "Stir.\nThen serve.")]
    [InlineData("Stir.\nThe onion?! Serve.", "Stir.\nServe.")]
    [InlineData("Add the\nonion. Stir.", "Add the\nStir.")]
    public void Apply_LeftOutNameAtTheStartOfALine_NeverJoinsTheLines(string text, string expected)
    {
        var step = Read(text, [Onion], [LeaveOut(0)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Theory]
    [InlineData("Fry the rice with the onion\nThe salt goes in last.", "Fry the rice with\nGoes in last.")]
    [InlineData("Fry the onion\nand the rice go in after.", "Fry\nand the rice go in after.")]
    [InlineData("Fry the rice,\nthe onion goes in after.", "Fry the rice,\nGoes in after.")]
    public void Apply_LeftOutNamesOnNeighbouringLines_KeepEachLineBreak(string text, string expected)
    {
        var step = Read(text, [Rice, Onion, Salt, Chicken], [LeaveOut(1), LeaveOut(2)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Fact]
    public void Apply_LeftOutDutchList_UsesDutchArticlesAndJoiners()
    {
        var step = Read("Bak de ui en het zout met de kip.", [Onion, Salt, Chicken], [LeaveOut(0)], "nl");

        Assert.Equal("Bak het zout met de kip.", step!.Step.Text);
    }

    [Theory]
    [InlineData("De ui is fijngesneden.", "Is fijngesneden.")]
    [InlineData("Snijd de rijst en de ui.", "Snijd de rijst.")]
    [InlineData("Voeg de rijst, de ui en de limoen toe.", "Voeg de rijst en de limoen toe.")]
    [InlineData("Snijd de rijst. De ui.", "Snijd de rijst.")]
    public void Apply_LeftOutDutchName_ReadsLikeTheEnglishCases(string text, string expected)
    {
        var step = Read(text, [Onion, Rice, Lime], [LeaveOut(0)], "nl");

        Assert.Equal(expected, step!.Step.Text);
    }

    [Fact]
    public void Apply_DutchStepThatIsOnlyTheLeftOutName_IsOmitted()
    {
        var step = Read("De ui.", [Onion], [LeaveOut(0)], "nl");

        Assert.Null(step);
    }

    [Fact]
    public void Apply_LeftOutNameAtTheStartOfTheStep_CapitalisesTheNextWord()
    {
        var step = Read("The onion is cut finely.", [Onion], [LeaveOut(0)]);

        Assert.Equal("Is cut finely.", step!.Step.Text);
    }

    [Fact]
    public void Apply_LeftOutNameNextToPunctuation_LeavesNoSpaceBeforeIt()
    {
        var step = Read("Peel and cut the onion, then rest.", [Onion], [LeaveOut(0)]);

        Assert.Equal("Peel and cut, then rest.", step!.Step.Text);
    }

    [Fact]
    public void Apply_LeftOutACommaBetweenClauses_IsNotASeparator()
    {
        var step = Read("Boil the water, add the onion.", [Onion], [LeaveOut(0)]);

        Assert.Equal("Boil the water, add.", step!.Step.Text);
    }

    [Theory]
    [InlineData("The onion.")]
    [InlineData("Onions")]
    [InlineData("an onion!")]
    public void Apply_LeftOutAllOfAStep_OmitsTheStep(string text)
    {
        var recipe = Recipe(
            [Onion],
            [new RecipeStep(text, 5, false), new RecipeStep("Serve.", null, false)],
            new RecipeVariation("Variation", [LeaveOut(0)], []));

        var steps = RecipeVariations.Apply(recipe, 1, "en").Steps;

        Assert.Equal(["Serve."], steps.Select(step => step.Step.Text));
    }

    [Fact]
    public void Apply_LeftOutNameOfAStep_KeepsTheMinutesAndThePrepFlag()
    {
        var recipe = Recipe(
            [Onion, Salt],
            [new RecipeStep("Cut the onion and the salt.", 7, true)],
            new RecipeVariation("Variation", [LeaveOut(0)], []));

        var step = RecipeVariations.Apply(recipe, 1, "en").Steps.Single();

        Assert.Equal(new RecipeStep("Cut the salt.", 7, true), step.Step);
    }

    [Fact]
    public void Rewrite_StepThatNamesNoChangedIngredient_IsTheSameStep()
    {
        var step = Read("Fry the chicken.", [Chicken, Onion], [LeaveOut(1)]);

        Assert.Equal("Fry the chicken.", step!.Step.Text);
        Assert.Empty(step.Swaps);
    }

    [Fact]
    public void Apply_TwoVariationsOfOneRecipe_ReadTheSameStepEachTheirOwnWay()
    {
        var recipe = Recipe(
            [Chicken, Onion, Salt],
            [new RecipeStep("Fry the chicken with the onion and the salt.", null, false)],
            new RecipeVariation("Vegan", [Replace(0, Tofu), LeaveOut(1)], []),
            new RecipeVariation("Plain", [LeaveOut(2)], []));

        Assert.Equal("Fry the tofu with the salt.", RecipeVariations.Apply(recipe, 1, "en").Steps.Single().Step.Text);
        Assert.Equal("Fry the chicken with the onion.", RecipeVariations.Apply(recipe, 2, "en").Steps.Single().Step.Text);
        Assert.Equal("Fry the chicken with the onion and the salt.", RecipeVariations.Apply(recipe, 0, "en").Steps.Single().Step.Text);
    }

    [Fact]
    public void Apply_ReplacedStep_IsNotRewritten()
    {
        var recipe = Recipe(
            [Onion],
            [new RecipeStep("Cut the onion.", null, false)],
            new RecipeVariation("Variation", [LeaveOut(0)], [new RecipeVariationStep("Cut the onion anyway.", null, false, 0, null)]));

        var step = RecipeVariations.Apply(recipe, 1, "en").Steps.Single();

        Assert.True(step.OwnStep);
        Assert.Equal("Cut the onion anyway.", step.Step.Text);
    }

    [Theory]
    [InlineData("Fry the rice. The onion and the lime go in last.", "Fry the rice. The lime go in last.")]
    [InlineData("Fry the rice.\nThe onion and the lime go in last.", "Fry the rice.\nThe lime go in last.")]
    [InlineData("Fry the rice, then add the onion and the lime.", "Fry the rice, then add the lime.")]
    public void Apply_LeftOutNameAtTheStartOfASentence_CapitalisesTheNextWord(string text, string expected)
    {
        var step = Read(text, [Onion, Lime], [LeaveOut(0)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Fact]
    public void Apply_LeftOutSentenceThatIsOnlyTheName_TakesItsFullStopToo()
    {
        var step = Read("Cook the rice. The onion.", [Onion], [LeaveOut(0)]);

        Assert.Equal("Cook the rice.", step!.Step.Text);
    }

    [Fact]
    public void Apply_LeftOutNameThatIsAWholeBullet_RemovesTheBullet()
    {
        var step = Read("Mix:\n- the onion\n- the rice", [Onion], [LeaveOut(0)]);

        Assert.Equal("Mix:\n- the rice", step!.Step.Text);
    }

    [Theory]
    [InlineData("- the onion\n- the rice", "- the rice")]
    [InlineData("Mix:\n- the onion\n- the onion\n- the rice", "Mix:\n- the rice")]
    [InlineData("- the rice\n- the onion\n- the onion", "- the rice")]
    [InlineData("- the onion\n- the onion\n- the rice", "- the rice")]
    [InlineData("- the onion\n\n- the rice", "- the rice")]
    [InlineData("Add rice.\n\n- the onion\n\nServe.", "Add rice.\n\nServe.")]
    [InlineData("Stir the rice with the onion\n- the onion\nServe.", "Stir the rice with\nServe.")]
    public void Apply_LeftOutNameThatIsAWholeBullet_RemovesTheBulletInEveryPlace(string text, string expected)
    {
        var step = Read(text, [Onion], [LeaveOut(0)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Theory]
    [InlineData("The onion. Add the rice.", "Add the rice.")]
    [InlineData("The onion, then stir.", "Then stir.")]
    [InlineData("Add the rice. The onion, then stir.", "Add the rice. Then stir.")]
    [InlineData("Add the rice.\nThe onion. Stir.", "Add the rice.\nStir.")]
    [InlineData("Fry the rice.\n\nThe onion. Stir.", "Fry the rice.\n\nStir.")]
    public void Apply_LeftOutSentenceThatIsOnlyTheName_TakesItsPunctuationAnywhere(string text, string expected)
    {
        var step = Read(text, [Onion], [LeaveOut(0)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Theory]
    [InlineData("The lime. The onion to taste.", "To taste.")]
    [InlineData("Serve with the rice. The lime. The onion.", "Serve with the rice.")]
    [InlineData("Stir. Onion. Lime.", "Stir.")]
    [InlineData("The lime.the onion and stir.", "And stir.")]
    public void Apply_TwoLeftOutSentencesInARow_ReadWithoutError(string text, string expected)
    {
        var step = Read(text, [Onion, Lime], [LeaveOut(0), LeaveOut(1)]);

        Assert.Equal(expected, step!.Step.Text);
    }

    [Fact]
    public void Apply_ManyShapesOfStepText_NeverThrowAndKeepTheSwapsInPlace()
    {
        // Steps built from names, punctuation, bullets and line breaks in every order: the rewrite must not fail on any of them.
        string[] pieces = ["the onion", "Onion", "the lime", "Lime", "the chicken", "chicken", "the rice", "stir", "and", "or", ".", ",", ":", " ", " ", "\n", "\n\n", "- ", "(", ")"];
        var seed = 20261210L;
        int Next(int limit)
        {
            seed = ((seed * 1103515245) + 12345) & 0x7fffffff;
            return (int)((seed >> 8) % limit);
        }

        for (var count = 0; count < 3000; count++)
        {
            var text = string.Concat(Enumerable.Range(0, 1 + Next(13)).Select(_ => pieces[Next(pieces.Length)]));

            var step = Read(text, [Chicken, Onion, Lime], [Replace(0, Tofu), LeaveOut(1), LeaveOut(2)]);

            foreach (var swap in step?.Swaps ?? [])
            {
                Assert.Equal("tofu", step!.Step.Text.Substring(swap.Start, swap.Length), ignoreCase: true);
            }
        }
    }

    [Fact]
    public void Apply_LeftOutNameAtTheEndOfALine_KeepsTheLineBreak()
    {
        var step = Read("Fry the onion\nThen add the rice.", [Onion], [LeaveOut(0)]);

        Assert.Equal("Fry\nThen add the rice.", step!.Step.Text);
    }
}
