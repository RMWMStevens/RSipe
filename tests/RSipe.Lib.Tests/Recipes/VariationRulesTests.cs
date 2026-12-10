using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class VariationRulesTests
{
    private static RecipeIngredientSave Line(int id) => new(100m, Unit.Gram, id, null, null, null, null, false);

    private static RecipeVariationChangeSave Replace(int from, int id = 9) => new(VariationChangeKind.Replace, from, Line(id));

    private static RecipeVariationChangeSave LeaveOut(int from) => new(VariationChangeKind.LeaveOut, from, null);

    private static RecipeVariationChangeSave Add(int id = 9) => new(VariationChangeKind.Add, null, Line(id));

    private static RecipeVariationStep Replaces(int step, string text = "Fry the tofu.") => new(text, null, false, step, null);

    private static RecipeVariationStep After(int step, string text = "Squeeze the lime.") => new(text, null, false, null, step);

    private static RecipeVariationSave Variation(string name, RecipeVariationChangeSave[]? changes = null, RecipeVariationStep[]? steps = null) =>
        new(name, changes ?? [LeaveOut(0)], steps ?? []);

    // Three lines and two steps.
    private static RecipeSave Recipe(params RecipeVariationSave[] variations) => new(
        "Chicken satay with rice",
        null,
        RecipeTypes.Dinner,
        4,
        YieldUnit.People,
        40,
        StepLayout.OneList,
        SourceKind.Own,
        null,
        null,
        null,
        1,
        [Line(1), Line(2), Line(3)],
        [new RecipeStep("Cook the rice.", 12, false), new RecipeStep("Fry the chicken.", null, false)],
        variations);

    private static string[] Fields(IEnumerable<RuleError> errors) => [.. errors.Select(error => $"{error.Field} {error.Rule}")];

    [Fact]
    public void CheckPublish_ValidVariations_HasNoErrors()
    {
        var recipe = Recipe(
            Variation("Vegan", [Replace(0), LeaveOut(1), Add()], [Replaces(1), After(-1), After(0)]),
            Variation("Spicy", [Add()]));

        Assert.Empty(RecipeRules.CheckPublish(recipe));
    }

    [Fact]
    public void CheckSave_NoVariationsList_IsTheSameAsNone()
    {
        Assert.Empty(RecipeRules.CheckSave(Recipe() with { Variations = null }));
    }

    [Theory]
    [InlineData("", RecipeRule.Required)]
    [InlineData("  ", RecipeRule.Required)]
    [InlineData("Line\nbreak", RecipeRule.ControlCharacters)]
    public void CheckSave_BadName_ReportsTheName(string name, RecipeRule rule)
    {
        var errors = RecipeRules.CheckSave(Recipe(Variation(name)));

        Assert.Equal(new RuleError("variations[0].name", rule), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_NameLength_IsLimitedTo60()
    {
        Assert.Empty(RecipeRules.CheckSave(Recipe(Variation(new string('a', 60)))));
        Assert.Equal(new RuleError("variations[0].name", RecipeRule.TooLong), Assert.Single(RecipeRules.CheckSave(Recipe(Variation(new string('a', 61))))));
    }

    [Theory]
    [InlineData("vegan")]
    [InlineData("  VEGAN ")]
    [InlineData("Végan")]
    public void CheckSave_SameNameIgnoringCaseAndAccents_IsNotUnique(string second)
    {
        var errors = RecipeRules.CheckSave(Recipe(Variation("Vegan"), Variation(second)));

        Assert.Equal(new RuleError("variations[1].name", RecipeRule.NotUnique), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_MoreThanTenVariations_IsTooMany()
    {
        var ten = Enumerable.Range(1, 10).Select(number => Variation($"V{number}")).ToArray();
        Assert.Empty(RecipeRules.CheckSave(Recipe(ten)));

        var eleven = Enumerable.Range(1, 11).Select(number => Variation($"V{number}")).ToArray();
        Assert.Equal(new RuleError("variations", RecipeRule.TooMany), Assert.Single(RecipeRules.CheckSave(Recipe(eleven))));
    }

    [Fact]
    public void CheckSave_MoreThan30Changes_IsTooMany()
    {
        // 3 lines can have 3 changes that point at a line; the other 27 add lines.
        RecipeVariationChangeSave[] thirty = [Replace(0), Replace(1), Replace(2), .. Enumerable.Range(0, 27).Select(_ => Add())];
        Assert.Empty(RecipeRules.CheckSave(Recipe(Variation("A", thirty))));

        Assert.Equal(new RuleError("variations[0].changes", RecipeRule.TooMany), Assert.Single(RecipeRules.CheckSave(Recipe(Variation("A", [.. thirty, Add()])))));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void CheckSave_ChangeOfALineThatIsNotThere_IsOutOfRange(int from)
    {
        Assert.Equal(new RuleError("variations[0].changes[0].fromLine", RecipeRule.OutOfRange), Assert.Single(RecipeRules.CheckSave(Recipe(Variation("A", [LeaveOut(from)])))));
        Assert.Equal(new RuleError("variations[0].changes[0].fromLine", RecipeRule.OutOfRange), Assert.Single(RecipeRules.CheckSave(Recipe(Variation("A", [Replace(from)])))));
    }

    [Fact]
    public void CheckSave_TwoChangesOfOneLine_IsNotUnique()
    {
        var errors = RecipeRules.CheckSave(Recipe(Variation("A", [Replace(1), LeaveOut(1)])));

        Assert.Equal(new RuleError("variations[0].changes[1].fromLine", RecipeRule.NotUnique), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_TheSameLineInTwoVariations_IsFine()
    {
        Assert.Empty(RecipeRules.CheckSave(Recipe(Variation("A", [LeaveOut(1)]), Variation("B", [LeaveOut(1)]))));
    }

    [Fact]
    public void CheckSave_ChangeShape_FollowsItsKind()
    {
        var wrong = new RecipeVariationChangeSave[]
        {
            new(VariationChangeKind.Replace, null, Line(9)),
            new(VariationChangeKind.Replace, 0, null),
            new(VariationChangeKind.LeaveOut, 1, Line(9)),
            new(VariationChangeKind.Add, 2, Line(9)),
            new(VariationChangeKind.Add, null, null),
            new((VariationChangeKind)9, 0, null),
        };

        Assert.Equal(
            [
                "variations[0].changes[0].fromLine Required",
                "variations[0].changes[1].to Required",
                "variations[0].changes[2].to UnknownValue",
                "variations[0].changes[3].fromLine UnknownValue",
                "variations[0].changes[4].to Required",
                "variations[0].changes[5].kind UnknownValue",
            ],
            Fields(RecipeRules.CheckSave(Recipe(Variation("A", wrong)))));
    }

    [Fact]
    public void CheckSave_NewLineOfAChange_FollowsTheLineRules()
    {
        var bad = new RecipeIngredientSave(-1m, (Unit)99, null, "", "xx", null, null, false);

        var errors = Fields(RecipeRules.CheckSave(Recipe(Variation("A", [new(VariationChangeKind.Add, null, bad)]))));

        Assert.Equal(
            [
                "variations[0].changes[0].to.amount OutOfRange",
                "variations[0].changes[0].to.unit UnknownValue",
                "variations[0].changes[0].to.ingredient Required",
                "variations[0].changes[0].to.newIngredientLanguage UnknownValue",
            ],
            errors);
    }

    [Fact]
    public void CheckSave_StepShape_ChoosesBetweenReplaceAndAfter()
    {
        var wrong = new RecipeVariationStep[]
        {
            new("a", null, false, null, null),
            new("b", null, false, 0, 0),
            new("c", null, false, 2, null),
            new("d", null, false, null, 2),
            new("e", null, false, null, -2),
            new("", 5000, false, 1, null),
        };

        Assert.Equal(
            [
                "variations[0].steps[0].replacesStep UnknownValue",
                "variations[0].steps[1].afterStep UnknownValue",
                "variations[0].steps[2].replacesStep OutOfRange",
                "variations[0].steps[3].afterStep OutOfRange",
                "variations[0].steps[4].afterStep OutOfRange",
                "variations[0].steps[5].text Required",
                "variations[0].steps[5].durationMinutes OutOfRange",
            ],
            Fields(RecipeRules.CheckSave(Recipe(Variation("A", null, wrong)))));
    }

    [Fact]
    public void CheckSave_TwoStepsReplacingOneStep_IsNotUnique()
    {
        var errors = RecipeRules.CheckSave(Recipe(Variation("A", null, [Replaces(0), Replaces(0)])));

        Assert.Equal(new RuleError("variations[0].steps[1].replacesStep", RecipeRule.NotUnique), Assert.Single(errors));
    }

    [Fact]
    public void CheckSave_StepAfterTheLastStepOrBeforeTheFirst_IsFine()
    {
        Assert.Empty(RecipeRules.CheckSave(Recipe(Variation("A", null, [After(-1), After(1)]))));
    }

    [Fact]
    public void CheckSave_VariationThatMakesThe50thStep_IsAccepted()
    {
        // 2 base steps: 48 added steps make 50.
        var fortyEight = Enumerable.Range(0, 48).Select(_ => After(1)).ToArray();

        Assert.Empty(RecipeRules.CheckSave(Recipe(Variation("A", null, fortyEight))));
    }

    [Fact]
    public void CheckSave_VariationThatMakesThe51stStep_IsTooMany()
    {
        var fortyNine = Enumerable.Range(0, 49).Select(_ => After(1)).ToArray();

        Assert.Equal(new RuleError("variations[0].steps", RecipeRule.TooMany), Assert.Single(RecipeRules.CheckSave(Recipe(Variation("A", null, fortyNine)))));
    }

    [Fact]
    public void CheckPublish_VariationWithoutChangeAndStep_NeedsOne()
    {
        var recipe = Recipe(Variation("A", [], []), Variation("B", [], [After(0)]));

        Assert.Empty(RecipeRules.CheckSave(recipe));
        Assert.Equal(new RuleError("variations[0]", RecipeRule.NeedsChange), Assert.Single(RecipeRules.CheckPublish(recipe)));
    }

    [Fact]
    public void CheckSave_EveryCodeOfTheList_IsAccepted()
    {
        var variations = Enum.GetValues<VariationCode>()
            .Select(code => Variation($"Variation {code}") with { Code = code })
            .ToArray();

        Assert.Empty(RecipeRules.CheckSave(Recipe(variations)));
    }

    [Fact]
    public void CheckSave_ACodeNotInTheList_IsAnUnknownValue()
    {
        var recipe = Recipe(Variation("Vegan") with { Code = (VariationCode)99 });

        Assert.Equal(new RuleError("variations[0].code", RecipeRule.UnknownValue), Assert.Single(RecipeRules.CheckSave(recipe)));
    }

    [Fact]
    public void CheckSave_MissingChangesOrSteps_AreRequired()
    {
        var errors = Fields(RecipeRules.CheckSave(Recipe(new RecipeVariationSave("A", null!, null!))));

        Assert.Equal(["variations[0].changes Required", "variations[0].steps Required"], errors);
    }
}
