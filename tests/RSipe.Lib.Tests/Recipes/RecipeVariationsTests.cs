using RSipe.Lib.Cooking;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeVariationsTests
{
    private static readonly IngredientName ChickenThigh = new(10, "kippendij", null, "chicken thigh", null);
    private static readonly IngredientName Soy = new(11, "sojasaus", null, "soy sauce", null);
    private static readonly IngredientName FishSauce = new(12, "vissaus", null, "fish sauce", null);
    private static readonly IngredientName CoconutMilk = new(13, "kokosmelk", null, "coconut milk", null);
    private static readonly IngredientName Peanut = new(14, "pindakaas", null, "peanut butter", null);
    private static readonly IngredientName Tofu = new(20, "tofu", null, "tofu", null);
    private static readonly IngredientName Lime = new(21, "limoen", "limoenen", "lime", "limes");

    private static RecipeIngredientLine Line(IngredientName ingredient, decimal amount, Unit unit, string? section = null) =>
        new(amount, unit, ingredient, section, null, false);

    private static RecipeStep Step(string text, bool prep = false) => new(text, null, prep);

    private static RecipeVariation Variation(string name, RecipeVariationChange[] changes, params RecipeVariationStep[] steps) =>
        new(name, changes, steps);

    private static RecipeDetails Recipe(params RecipeVariation[] variations) => new(
        1,
        "Chicken satay",
        null,
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        45,
        StepLayout.OneList,
        SourceKind.Own,
        null,
        null,
        null,
        false,
        true,
        "Ann",
        3,
        [
            Line(ChickenThigh, 600, Unit.Gram),
            Line(Soy, 2, Unit.Tablespoon),
            Line(FishSauce, 1, Unit.Tablespoon),
            Line(CoconutMilk, 400, Unit.Millilitre, "For the sauce"),
            Line(Peanut, 150, Unit.Gram, "For the sauce"),
        ],
        [Step("Cut the meat.", prep: true), Step("Fry it."), Step("Serve.")],
        variations,
        []);

    private static ContributedVariation Contributed(int id, RecipeVariation variation) => new(id, "Bo", false, false, false, variation, []);

    private static RecipeVariationChange Replace(int from, RecipeIngredientLine to) => new(VariationChangeKind.Replace, from, to);

    private static RecipeVariationChange LeaveOut(int from) => new(VariationChangeKind.LeaveOut, from, null);

    private static RecipeVariationChange Add(RecipeIngredientLine to) => new(VariationChangeKind.Add, null, to);

    private static string[] Names(AppliedRecipe applied) => [.. applied.Lines.Select(line => line.Line.Ingredient.NameEn!)];

    // Prep, prep, cook, cook: Prep meets Cook after step 2 (position 1).
    private static RecipeDetails PrepFirstRecipe(params RecipeVariationStep[] added) => Recipe(Variation("Vegan", [], added)) with
    {
        StepLayout = StepLayout.PrepFirst,
        Steps = [Step("Cut the tofu.", prep: true), Step("Soak the rice.", prep: true), Step("Fry.", prep: false), Step("Serve.", prep: false)],
    };

    private static string[] PrepFirstOrder(RecipeVariationStep added)
    {
        var applied = RecipeVariations.Apply(PrepFirstRecipe(added), 1, "en");
        var steps = CookingSteps.Of(StepLayout.PrepFirst, applied.Steps);
        return [.. steps.Steps.Select(step => step.Text)];
    }

    [Fact]
    public void Apply_PrepFirst_AStepAddedInsidePrep_StaysInPrepWhateverItsSwitch()
    {
        var order = PrepFirstOrder(new RecipeVariationStep("Press the tofu.", null, false, null, 0));

        Assert.Equal(["Cut the tofu.", "Press the tofu.", "Soak the rice.", "Fry.", "Serve."], order);
    }

    [Fact]
    public void Apply_PrepFirst_AStepAddedInsideCook_StaysInCookWhateverItsSwitch()
    {
        var order = PrepFirstOrder(new RecipeVariationStep("Taste it.", null, true, null, 2));

        Assert.Equal(["Cut the tofu.", "Soak the rice.", "Fry.", "Taste it.", "Serve."], order);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Apply_PrepFirst_AStepAddedWherePrepMeetsCook_FollowsItsSwitch(bool prep, int prepSteps)
    {
        var applied = RecipeVariations.Apply(PrepFirstRecipe(new RecipeVariationStep("Drain the rice.", null, prep, null, 1)), 1, "en");

        var steps = CookingSteps.Of(StepLayout.PrepFirst, applied.Steps);

        Assert.Equal(["Cut the tofu.", "Soak the rice.", "Drain the rice.", "Fry.", "Serve."], steps.Steps.Select(step => step.Text));
        Assert.Equal(prepSteps, steps.PrepCount);
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    public void AddedStepPicksGroup_OnlyAfterTheLastPrepStep(int after, bool expected) =>
        Assert.Equal(expected, RecipeVariations.AddedStepPicksGroup(PrepFirstRecipe().Steps, after));

    [Fact]
    public void AddedStepPicksGroup_WithNoPrepStep_PicksBeforeTheFirstStep() =>
        Assert.True(RecipeVariations.AddedStepPicksGroup([Step("Fry."), Step("Serve.")], -1));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    public void Apply_NoSuchVariation_GivesTheRecipeAsWritten(int number)
    {
        var applied = RecipeVariations.Apply(Recipe(), number, "en");

        Assert.Null(applied.VariationName);
        Assert.Equal(["chicken thigh", "soy sauce", "fish sauce", "coconut milk", "peanut butter"], Names(applied));
        Assert.All(applied.Lines, line => Assert.Equal(AppliedLineKind.Base, line.Kind));
        Assert.Equal(["Cut the meat.", "Fry it.", "Serve."], applied.Steps.Select(step => step.Step.Text));
        Assert.All(applied.Steps, step => Assert.False(step.OwnStep));
    }

    [Fact]
    public void Apply_AVariation_GivesItsCode()
    {
        var recipe = Recipe(Variation("Hot", [LeaveOut(0)]) with { Code = VariationCode.Spicy });

        var applied = RecipeVariations.Apply(recipe, 1, "en");

        Assert.Equal(VariationCode.Spicy, applied.Code);
    }

    [Fact]
    public void Apply_TheOriginal_GivesNoCode()
    {
        var recipe = Recipe(Variation("Hot", [LeaveOut(0)]) with { Code = VariationCode.Spicy });

        var applied = RecipeVariations.Apply(recipe, 0, "en");

        Assert.Null(applied.Code);
    }

    [Fact]
    public void Apply_Replace_TakesThePlaceAndTheSectionOfTheLine()
    {
        var tofu = Line(Tofu, 400, Unit.Gram, "Ignored section");
        var recipe = Recipe(Variation("Vegan", [Replace(3, tofu)]));

        var applied = RecipeVariations.Apply(recipe, 1, "en");

        Assert.Equal("Vegan", applied.VariationName);
        Assert.Equal(["chicken thigh", "soy sauce", "fish sauce", "tofu", "peanut butter"], Names(applied));
        var replaced = applied.Lines[3];
        Assert.Equal(AppliedLineKind.Replaced, replaced.Kind);
        Assert.Equal(CoconutMilk, replaced.InsteadOf);
        Assert.Equal("For the sauce", replaced.Line.Section);
        Assert.Equal(400m, replaced.Line.Amount);
    }

    [Fact]
    public void Apply_LeaveOut_RemovesTheLine()
    {
        var applied = RecipeVariations.Apply(Recipe(Variation("Plain", [LeaveOut(2), LeaveOut(0)])), 1, "en");

        Assert.Equal(["soy sauce", "coconut milk", "peanut butter"], Names(applied));
    }

    [Fact]
    public void Apply_Add_GoesAtTheEndOfItsSection()
    {
        var recipe = Recipe(Variation("Fresh", [
            Add(Line(Lime, 1, Unit.Piece, "For the sauce")),
            Add(Line(Tofu, 200, Unit.Gram)),
            Add(Line(Soy, 1, Unit.Teaspoon, "Garnish"))]));

        var applied = RecipeVariations.Apply(recipe, 1, "en");

        // "For the sauce" ends after peanut butter; no section is the first group; "Garnish" has no lines yet.
        Assert.Equal(["chicken thigh", "soy sauce", "fish sauce", "tofu", "coconut milk", "peanut butter", "lime", "soy sauce"], Names(applied));
        Assert.Equal(AppliedLineKind.Added, applied.Lines[6].Kind);
        Assert.Null(applied.Lines[6].InsteadOf);
    }

    [Fact]
    public void Apply_AddToAnEmptiedSection_GoesAtTheEnd()
    {
        var recipe = Recipe(Variation("Fresh", [LeaveOut(3), LeaveOut(4), Add(Line(Lime, 1, Unit.Piece, "For the sauce"))]));

        var applied = RecipeVariations.Apply(recipe, 1, "en");

        Assert.Equal(["chicken thigh", "soy sauce", "fish sauce", "lime"], Names(applied));
    }

    [Fact]
    public void Apply_Steps_ReplaceOneAndPlaceTheOwnOnesWhereTheAuthorPutThem()
    {
        var recipe = Recipe(Variation(
            "Vegan",
            [],
            new RecipeVariationStep("Press the tofu.", 15, true, null, -1),
            new RecipeVariationStep("Fry the tofu.", 8, false, 1, null),
            new RecipeVariationStep("Squeeze the lime.", null, false, null, 1),
            new RecipeVariationStep("Garnish.", null, false, null, 1)));

        var applied = RecipeVariations.Apply(recipe, 1, "en");

        Assert.Equal(["Press the tofu.", "Cut the meat.", "Fry the tofu.", "Squeeze the lime.", "Garnish.", "Serve."], applied.Steps.Select(step => step.Step.Text));
        Assert.Equal([true, false, true, true, true, false], applied.Steps.Select(step => step.OwnStep));
        Assert.Equal(15, applied.Steps[0].Step.DurationMinutes);
        Assert.True(applied.Steps[0].Step.IsPrep);
        Assert.Equal(8, applied.Steps[2].Step.DurationMinutes);
    }

    [Fact]
    public void Apply_TwoVariations_ReadSeparately()
    {
        var recipe = Recipe(
            Variation("Vegan", [Replace(0, Line(Tofu, 400, Unit.Gram))]),
            Variation("Spicy", [Add(Line(Lime, 1, Unit.Piece, "For the sauce"))]));

        var vegan = RecipeVariations.Apply(recipe, 1, "en");
        var spicy = RecipeVariations.Apply(recipe, 2, "en");

        Assert.Equal("tofu", vegan.Lines[0].Line.Ingredient.NameEn);
        Assert.DoesNotContain("lime", Names(vegan));
        Assert.Equal("chicken thigh", spicy.Lines[0].Line.Ingredient.NameEn);
        Assert.Equal("lime", spicy.Lines[^1].Line.Ingredient.NameEn);
    }

    [Fact]
    public void Apply_ReplacingStep_StaysInTheGroupOfTheStepItReplaces()
    {
        // The base steps are "Cut the meat." (prep), "Fry it." and "Serve."; the replacing steps were saved with the other flag.
        var recipe = Recipe(Variation(
            "Vegan",
            [],
            new RecipeVariationStep("Cut the tofu.", null, false, 0, null),
            new RecipeVariationStep("Fry the tofu.", null, true, 1, null)));

        var applied = RecipeVariations.Apply(recipe, 1, "en");

        Assert.Equal([true, false, false], applied.Steps.Select(step => step.Step.IsPrep));
    }

    [Fact]
    public void Apply_ChangeThatPointsAtNoLine_IsIgnored()
    {
        var applied = RecipeVariations.Apply(Recipe(Variation("Odd", [LeaveOut(9), Replace(-1, Line(Tofu, 1, Unit.Piece))])), 1, "en");

        Assert.Equal(5, applied.Lines.Count);
    }

    [Theory]
    [InlineData(null, 2, RecipeVariations.Original)]
    [InlineData(0, 2, RecipeVariations.Original)]
    [InlineData(-1, 2, RecipeVariations.Original)]
    [InlineData(1, 2, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(3, 2, RecipeVariations.Original)]
    [InlineData(1, 0, RecipeVariations.Original)]
    public void Pick_Number_GivesTheVariationOrTheOriginal(int? number, int count, int expected)
    {
        var recipe = Recipe([.. Enumerable.Range(0, count).Select(index => Variation($"V{index}", []))]);

        var picked = RecipeVariations.Pick(number, recipe);

        Assert.Equal(expected, picked);
    }

    [Fact]
    public void Number_OfAContributedVariation_IsItsNegativeId()
    {
        Assert.Equal(-12, ContributedVariation.NumberOf(12));
        Assert.Equal(-7, Contributed(7, Variation("Vegan", [])).Number);
    }

    [Theory]
    [InlineData(-12, -12)]
    [InlineData(-13, RecipeVariations.Original)]
    [InlineData(1, 1)]
    public void Pick_ContributedNumber_GivesItOnlyWhenTheRecipeHasIt(int number, int expected)
    {
        var recipe = Recipe(Variation("Author's", [])) with { ContributedVariations = [Contributed(12, Variation("Tofu", []))] };

        Assert.Equal(expected, RecipeVariations.Pick(number, recipe));
    }

    [Fact]
    public void Apply_AContributedVariationWithAProblem_LeavesOutTheChangeAndTheStepThatDoNotFit()
    {
        var variation = Variation("Tofu", [Replace(0, Line(Tofu, 400, Unit.Gram))], new RecipeVariationStep("Press the tofu.", null, false, null, 1));
        var marked = new ContributedVariation(12, "Bo", false, false, true, variation, [new ContributedProblem(0, null, null, null), new ContributedProblem(null, 0, null, "Fry it.")]);
        var recipe = Recipe() with { ContributedVariations = [marked] };

        var applied = RecipeVariations.Apply(recipe, -12, "en");

        Assert.Equal("chicken thigh", Names(applied)[0]);
        Assert.Equal(3, applied.Steps.Count);
    }

    [Fact]
    public void Apply_ContributedNumber_AppliesThatVariation()
    {
        var recipe = Recipe(Variation("Author's", [LeaveOut(0)])) with
        {
            ContributedVariations = [Contributed(12, Variation("Tofu", [Replace(0, Line(Tofu, 400, Unit.Gram))]))],
        };

        var applied = RecipeVariations.Apply(recipe, -12, "en");

        Assert.Equal("Tofu", applied.VariationName);
        Assert.Equal("tofu", Names(applied)[0]);
        Assert.Equal(5, applied.Lines.Count);
    }

    [Theory]
    [InlineData("0", true, 0)]
    [InlineData("10", true, 10)]
    [InlineData("-12", true, -12)]
    [InlineData("11", false, 0)]
    [InlineData("-2147483648", false, 0)]
    [InlineData("x", false, 0)]
    [InlineData("", false, 0)]
    public void TryParseNumber_ReadsAStoredNumberInTheRange(string text, bool ok, long expected)
    {
        Assert.Equal(ok, RecipeVariations.TryParseNumber(text, out var number));
        if (ok)
        {
            Assert.Equal(expected, number);
        }
    }

    [Fact]
    public void ResultLines_ChangesApplied_AreTheLinesOfTheVariation()
    {
        RecipeIngredientLine[] lines = [Line(ChickenThigh, 600m, Unit.Gram), Line(Soy, 1m, Unit.Tablespoon)];
        RecipeVariationChange[] changes = [new(VariationChangeKind.Replace, 0, Line(Tofu, 400m, Unit.Gram))];

        var result = RecipeVariations.ResultLines(lines, changes);

        Assert.Equal(["tofu", "soy sauce"], result.Select(line => line.Ingredient.NameEn));
    }
}
