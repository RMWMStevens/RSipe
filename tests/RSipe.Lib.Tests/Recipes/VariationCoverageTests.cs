using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class VariationCoverageTests
{
    private static readonly CoverageIngredient Chicken = CoverageIngredient.Of(new IngredientName(1, "kippendij", null, "chicken thigh", null));
    private static readonly CoverageIngredient Soy = CoverageIngredient.Of(new IngredientName(2, "sojasaus", null, "soy sauce", null));
    private static readonly CoverageIngredient Fish = CoverageIngredient.Of(new IngredientName(3, "vissaus", null, "fish sauce", null));
    private static readonly CoverageIngredient Tofu = CoverageIngredient.Of(new IngredientName(4, "tofu", null, "tofu", null));
    private static readonly CoverageIngredient Lime = CoverageIngredient.Of(new IngredientName(5, "limoen", "limoenen", "lime", "limes"));

    private static readonly CoverageIngredient?[] Base = [Chicken, Soy, Fish];

    private static RecipeStep[] Steps(params string[] texts) => [.. texts.Select(text => new RecipeStep(text, null, false))];

    private static CoverageChange Replace(int from, CoverageIngredient to) => new(VariationChangeKind.Replace, from, to);

    private static CoverageChange LeaveOut(int from) => new(VariationChangeKind.LeaveOut, from, null);

    private static CoverageChange Add(CoverageIngredient to) => new(VariationChangeKind.Add, null, to);

    private static RecipeVariationStep Own(string text, int? replaces = null, int? after = null) => new(text, null, false, replaces, after);

    [Fact]
    public void Ingredients_Replace_KeepsThePositionUnderTheNewKeyWithBothNames()
    {
        var ingredients = VariationCoverage.Ingredients(Base, [Replace(0, Tofu)]);

        Assert.Equal([Tofu.Key, Soy.Key, Fish.Key], ingredients.Select(ingredient => ingredient.Key));
        Assert.Equal(["tofu", "kippendij", "chicken thigh"], ingredients[0].Names);
    }

    [Fact]
    public void Ingredients_LeaveOutAndAdd_DropTheLineAndAppendTheNewOne()
    {
        var ingredients = VariationCoverage.Ingredients(Base, [LeaveOut(1), Add(Lime)]);

        Assert.Equal([Chicken.Key, Fish.Key, Lime.Key], ingredients.Select(ingredient => ingredient.Key));
    }

    [Fact]
    public void Ingredients_TwoLinesOfOneKey_MergeIntoOne()
    {
        var ingredients = VariationCoverage.Ingredients([Soy, Soy, Fish], []);

        Assert.Equal([Soy.Key, Fish.Key], ingredients.Select(ingredient => ingredient.Key));
    }

    [Fact]
    public void Ingredients_LeavingOutOneOfTwoLinesOfAnIngredient_KeepsTheOther()
    {
        var ingredients = VariationCoverage.Ingredients([Soy, Soy, Fish], [LeaveOut(0)]);

        Assert.Equal([Soy.Key, Fish.Key], ingredients.Select(ingredient => ingredient.Key));
    }

    [Fact]
    public void Ingredients_ChangeThatPointsAtNoLine_IsIgnored()
    {
        var ingredients = VariationCoverage.Ingredients(Base, [LeaveOut(7), Replace(-1, Tofu)]);

        Assert.Equal(3, ingredients.Count);
    }

    [Fact]
    public void Ingredients_ALineWithoutAnIngredient_CountsForNothing()
    {
        var ingredients = VariationCoverage.Ingredients([null, Soy], [Replace(0, Tofu)]);

        Assert.Equal([Tofu.Key, Soy.Key], ingredients.Select(ingredient => ingredient.Key));
    }

    [Fact]
    public void Missing_ReplacementNamedByTheOriginalOrTheNewName_IsCovered()
    {
        var changes = new[] { Replace(0, Tofu) };

        Assert.Empty(VariationCoverage.Missing([Chicken], Steps("Fry the chicken thigh."), changes, []));
        Assert.Empty(VariationCoverage.Missing([Chicken], Steps("Fry the tofu."), changes, []));
        Assert.Equal([Tofu.Key], VariationCoverage.Missing([Chicken], Steps("Fry the rice."), changes, []));
    }

    [Fact]
    public void Missing_ShorterNameInsideALeftOutLongerName_IsNotNamedByIt()
    {
        var redOnion = CoverageIngredient.Of(new IngredientName(6, "rode ui", null, "red onion", null));
        var onion = CoverageIngredient.Of(new IngredientName(7, "ui", null, "onion", null));

        Assert.Equal([onion.Key], VariationCoverage.Missing([redOnion, onion], Steps("Fry the red onion.", "Chop the rice."), [LeaveOut(0)], []));
        Assert.Empty(VariationCoverage.Missing([redOnion, onion], Steps("Fry the red onion.", "Chop the onion."), [LeaveOut(0)], []));
    }

    [Fact]
    public void Missing_AddedIngredient_NeedsAStepThatNamesIt()
    {
        var changes = new[] { Add(Lime) };

        Assert.Equal([Lime.Key], VariationCoverage.Missing([Soy], Steps("Add the soy sauce."), changes, []));
        Assert.Empty(VariationCoverage.Missing([Soy], Steps("Add the soy sauce and the lime."), changes, []));
        Assert.Empty(VariationCoverage.Missing([Soy], Steps("Add the soy sauce."), changes, [Own("Squeeze the lime.", after: 0)]));
    }

    [Fact]
    public void Missing_LeftOutIngredient_NeedsNoStep()
    {
        Assert.Empty(VariationCoverage.Missing([Soy, Fish], Steps("Add the soy sauce."), [LeaveOut(1)], []));
    }

    [Fact]
    public void Missing_ReplacedStepThatDropsAMention_LeavesTheIngredientMissing()
    {
        var steps = Steps("Add the soy sauce.", "Add the fish sauce.");

        Assert.Equal([Fish.Key], VariationCoverage.Missing([Soy, Fish], steps, [], [Own("Add something else.", replaces: 1)]));
        Assert.Empty(VariationCoverage.Missing([Soy, Fish], steps, [], [Own("Add the fish sauce slowly.", replaces: 1)]));
    }

    [Fact]
    public void StepTexts_UseTheReplacingTextAndAppendTheAddedSteps()
    {
        var texts = VariationCoverage.StepTexts(Steps("one", "two"), [Own("two for the variation", replaces: 1), Own("three", after: 1)]);

        Assert.Equal(["one", "two for the variation", "three"], texts);
    }

    [Fact]
    public void CheckVariationCoverage_NamesTheVariationThatMissesAnIngredient()
    {
        var variations = new List<(RecipeVariationSave, IReadOnlyList<CoverageIngredient?>)>
        {
            (new RecipeVariationSave("Vegan", [new(VariationChangeKind.Add, null, null)], []), [Lime]),
            (new RecipeVariationSave("Fresh", [new(VariationChangeKind.Add, null, null)], [Own("Squeeze the lime.", after: 0)]), [Lime]),
        };

        var errors = RecipeRules.CheckVariationCoverage([Soy], Steps("Add the soy sauce."), variations);

        Assert.Equal(new RuleError("variations[0].steps.ingredients", RecipeRule.NeedsIngredientsInSteps), Assert.Single(errors));
    }

    [Fact]
    public void CheckVariationCoverage_NoBaseSteps_ReportsNothing()
    {
        var variations = new List<(RecipeVariationSave, IReadOnlyList<CoverageIngredient?>)>
        {
            (new RecipeVariationSave("Vegan", [new(VariationChangeKind.Add, null, null)], []), [Lime]),
        };

        Assert.Empty(RecipeRules.CheckVariationCoverage([Soy], [], variations));
    }
}
