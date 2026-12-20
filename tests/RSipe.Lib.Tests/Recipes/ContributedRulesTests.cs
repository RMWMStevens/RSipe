using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class ContributedRulesTests
{
    private static RecipeIngredientSave Line(int id) => new(100m, Unit.Gram, id, null, null, null, null, false);

    private static RecipeVariationChangeSave Replace(int from) => new(VariationChangeKind.Replace, from, Line(9));

    private static RecipeVariationChangeSave LeaveOut(int from) => new(VariationChangeKind.LeaveOut, from, null);

    private static ContributedVariationSave Save(string name = "Tofu", RecipeVariationChangeSave[]? changes = null, RecipeVariationStep[]? steps = null) =>
        new(3, name, changes ?? [LeaveOut(0)], steps ?? []);

    private static string[] Fields(IEnumerable<RuleError> errors) => [.. errors.Select(error => $"{error.Field} {error.Rule}")];

    // The recipe has 3 lines and 2 steps.
    private static IReadOnlyList<RuleError> Check(ContributedVariationSave save, params string[] taken) => RecipeRules.CheckContributed(save, 3, 2, taken);

    [Fact]
    public void CheckContributed_ValidVariation_HasNoErrors()
    {
        var save = Save(changes: [Replace(0), LeaveOut(1)], steps: [new("Fry the tofu.", null, false, 1, null), new("Squeeze.", 2, false, null, -1)]);

        Assert.Empty(Check(save));
    }

    [Fact]
    public void CheckContributed_BrokenRules_AreNamedUnderVariationsZero()
    {
        var errors = Check(Save("", [LeaveOut(7)], [new("", null, false, 5, null)]));

        Assert.Equal(
            [
                "variations[0].name Required",
                "variations[0].changes[0].fromLine OutOfRange",
                "variations[0].steps[0].text Required",
                "variations[0].steps[0].replacesStep OutOfRange",
            ],
            Fields(errors));
    }

    [Theory]
    [InlineData("vegan")]
    [InlineData(" VEGAN ")]
    [InlineData("Végan")]
    public void CheckContributed_NameOfAnotherVariation_IsNotUnique_IgnoringCaseAndAccents(string name)
    {
        var errors = Check(Save(name), "Vegan");

        Assert.Equal(new RuleError("variations[0].name", RecipeRule.NotUnique), Assert.Single(errors));
    }

    [Fact]
    public void CheckContributed_NoChangeAndNoStep_NeedsAChange()
    {
        var errors = Check(Save(changes: [], steps: []));

        Assert.Equal(new RuleError("variations[0]", RecipeRule.NeedsChange), Assert.Single(errors));
    }

    [Fact]
    public void CheckContributed_AStepAlone_IsEnough()
    {
        Assert.Empty(Check(Save(changes: [], steps: [new("Serve with lime.", null, false, null, 1)])));
    }

    [Fact]
    public void CheckContributed_ACodeNotInTheList_IsUnknown()
    {
        var errors = Check(Save() with { Code = (VariationCode)99 });

        Assert.Equal(new RuleError("variations[0].code", RecipeRule.UnknownValue), Assert.Single(errors));
    }

    [Fact]
    public void CheckContributed_MoreThanThirtyChanges_IsTooMany()
    {
        RecipeVariationChangeSave[] many = [.. Enumerable.Range(0, 31).Select(_ => new RecipeVariationChangeSave(VariationChangeKind.Add, null, Line(9)))];

        Assert.Equal(new RuleError("variations[0].changes", RecipeRule.TooMany), Assert.Single(Check(Save(changes: many))));
    }

    [Fact]
    public void CheckContributed_ANullList_IsRequired_NotACrash()
    {
        var errors = Check(new ContributedVariationSave(3, "Tofu", null!, null!));

        Assert.Equal(["variations[0].changes Required", "variations[0].steps Required"], Fields(errors));
    }

    [Fact]
    public void CheckContributed_GapInAChangeLinesNewIngredientName_IsRefused()
    {
        var save = Save(changes: [new RecipeVariationChangeSave(VariationChangeKind.Add, null, new RecipeIngredientSave(100m, Unit.Gram, null, "…", "nl", null, null, false))]);

        Assert.Contains(new RuleError("variations[0].changes[0].to.ingredient", RecipeRule.HasGap), Check(save));
    }
}
