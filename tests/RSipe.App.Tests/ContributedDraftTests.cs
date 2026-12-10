using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The contributed variation's draft keeps the recipe's lines and steps in the server's order, so the saved
/// positions are the ones the variation was made on.
/// </summary>
public sealed class ContributedDraftTests
{
    private static readonly IngredientName Soy = new(1, "sojasaus", null, "soy sauce", null);
    private static readonly IngredientName Chicken = new(2, "kip", null, "chicken", null);
    private static readonly IngredientName Tofu = new(4, "tofu", null, "tofu", null);

    private static RecipeIngredientLine Line(IngredientName name, decimal? amount = 100m) => new(amount, Unit.Gram, name, null, null, false);

    // A prep-first recipe whose cook step comes before its prep step: the draft must not put the prep step first.
    private static RecipeDetails Satay(
        IReadOnlyList<RecipeVariation>? variations = null,
        IReadOnlyList<ContributedVariation>? contributed = null) => new(
        5, "Satay", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.PrepFirst,
        SourceKind.Own, null, null, null, false, true, "Ann", 3,
        [Line(Soy), Line(Chicken)],
        [new RecipeStep("Fry the chicken in the soy sauce.", null, false), new RecipeStep("Cut the chicken.", null, true)],
        variations ?? [],
        contributed ?? []);

    private static ContributedVariation Existing(int id = 12) => new(
        id, "Bo", true, true, false,
        new RecipeVariation(
            "Tofu",
            [new RecipeVariationChange(VariationChangeKind.Replace, 1, Line(Tofu, 400m))],
            [new RecipeVariationStep("Fry the tofu in the soy sauce.", 7, false, 0, null), new RecipeVariationStep("Serve.", null, false, null, 1)],
            VariationCode.Vegan),
        []);

    [Fact]
    public void ToSave_OfAnExistingVariation_GivesTheSamePositionsAndTheRecipesVersion()
    {
        var draft = ContributedDraft.Of(Satay(contributed: [Existing()]), Existing());

        var (save, unreadable) = draft.ToSave("en");

        Assert.Empty(unreadable);
        Assert.Equal(3, save.Version);
        Assert.Equal(("Tofu", VariationCode.Vegan), (save.Name, save.Code));
        var change = Assert.Single(save.Changes);
        Assert.Equal((VariationChangeKind.Replace, 1, 4, 400m), (change.Kind, change.FromLine, change.To!.IngredientId, change.To.Amount));
        Assert.Equal(new RecipeVariationStep("Fry the tofu in the soy sauce.", 7, false, 0, null), save.Steps[0]);
        Assert.Equal(new RecipeVariationStep("Serve.", null, false, null, 1), save.Steps[1]);
    }

    [Fact]
    public void Of_AChangeOrStepThatDoesNotMatchTheRecipe_IsLeftOutOfTheDraft()
    {
        var marked = Existing() with
        {
            NeedsUpdate = true,
            Problems = [new ContributedProblem(0, null, Line(Chicken), null), new ContributedProblem(null, 0, null, "Cut the chicken.")],
        };

        var draft = ContributedDraft.Of(Satay(contributed: [marked]), marked);

        Assert.Empty(draft.Variation.Changes);
        Assert.Equal(["Serve."], draft.Variation.Steps.Select(step => step.Step.Text));
    }

    [Fact]
    public void Of_APrepFirstRecipe_KeepsTheStepsInTheServersOrder()
    {
        var draft = ContributedDraft.Of(Satay(), null);

        Assert.Equal(["Fry the chicken in the soy sauce.", "Cut the chicken."], draft.Draft.Steps.Select(step => step.Text));
    }

    [Fact]
    public void Check_ANewEmptyVariation_AsksForANameAndAChange()
    {
        var draft = ContributedDraft.Of(Satay(), null);

        var errors = draft.Check("en", out _);

        Assert.Equal(
            ["variations[0].name Required", "variations[0] NeedsChange"],
            errors.Select(error => $"{error.Field} {error.Rule}").Order(StringComparer.Ordinal).Reverse());
    }

    [Fact]
    public void Check_AnAmountThatIsNotANumber_ShowsOnlyTheNumberError()
    {
        var draft = ContributedDraft.Of(Satay(contributed: [Existing()]), Existing());
        draft.Variation.Changes[0].To!.AmountText = "a lot";

        var errors = draft.Check("en", out _);

        Assert.Equal(new RuleError("variations[0].changes[0].to.amount", RecipeRule.NotANumber), Assert.Single(errors));
    }

    [Fact]
    public void Check_TheNameOfTheAuthorsOrAnotherContributedVariation_IsNotUnique_ButOwnNameIsFine()
    {
        var authors = new RecipeVariation("Vegan", [], [], VariationCode.Vegan);
        var other = new ContributedVariation(13, "Cy", false, false, false, new RecipeVariation("Spicy", [new(VariationChangeKind.LeaveOut, 0, null)], [], VariationCode.Spicy), []);
        var recipe = Satay([authors], [Existing(), other]);
        var draft = ContributedDraft.Of(recipe, Existing());

        Assert.DoesNotContain(draft.Check("en", out _), error => error.Rule == RecipeRule.NotUnique);

        draft.Variation.Name = "spicy";
        Assert.Contains(draft.Check("en", out _), error => error is { Field: "variations[0].name", Rule: RecipeRule.NotUnique });
        draft.Variation.Name = "VEGAN";
        Assert.Contains(draft.Check("en", out _), error => error is { Field: "variations[0].name", Rule: RecipeRule.NotUnique });
    }

    [Fact]
    public void Check_AnAddedIngredientNoStepNames_NeedsItInTheSteps()
    {
        var draft = ContributedDraft.Of(Satay(contributed: [Existing()]), Existing());
        Assert.DoesNotContain(draft.Check("en", out _), error => error.Rule == RecipeRule.NeedsIngredientsInSteps);

        draft.Variation.Changes.Add(new ChangeDraft(VariationChangeKind.Add, null, new LineDraft { NewName = "black garlic", AmountText = "1", Unit = Unit.Piece }));

        Assert.Contains(draft.Check("en", out _), error => error is { Field: "variations[0].steps.ingredients", Rule: RecipeRule.NeedsIngredientsInSteps });
    }

    [Fact]
    public void ResultIngredients_AreTheLinesWithTheChangesApplied_AndATypedOneHasNoLabel()
    {
        var draft = ContributedDraft.Of(Satay(contributed: [Existing()]), Existing());
        draft.Variation.Changes.Add(new ChangeDraft(VariationChangeKind.Add, null, new LineDraft { NewName = "black garlic" }));

        var result = draft.Draft.ResultIngredients(draft.Variation);

        Assert.Equal(["soy sauce", "tofu", "black garlic"], result.Select(ingredient => ingredient.NameEn));
        Assert.Null(result[2].Diet);
    }
}
