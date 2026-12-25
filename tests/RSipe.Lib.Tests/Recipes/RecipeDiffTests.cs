using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

/// <summary>What differs between an old state of a recipe and the current one.</summary>
public sealed class RecipeDiffTests
{
    private static RecipeIngredientSave Line(int id, decimal amount) => new(amount, Unit.Gram, id, null, null, null, null, false);

    private static RecipeStep Step(string text) => new(text, null, false);

    private static readonly RecipeSave Now = new(
        "Soup", "Warm.", RecipeTypes.Dinner, 4, YieldUnit.People, 30, StepLayout.OneList, SourceKind.Own, null, null, null, 3,
        [Line(1, 100), Line(2, 200), Line(3, 300)],
        [Step("Chop."), Step("Boil."), Step("Serve.")],
        [new RecipeVariationSave("Mild", [new(VariationChangeKind.LeaveOut, 2, null)], [new("Stir.", null, false, 1, null)])],
        "en");

    [Fact]
    public void TheSameRecipe_DiffersNowhere()
    {
        var diff = RecipeDiff.Of(Now, Now with { Version = 9 });

        Assert.Equal((RecipeDiffFields.None, 0, 0, 0), (diff.Fields, diff.Ingredients, diff.Steps, diff.Variations));
        Assert.DoesNotContain(true, diff.IngredientDiffers.Concat(diff.StepDiffers).Concat(diff.VariationDiffers));
    }

    [Fact]
    public void AVersionWithoutStyleAndSpice_DiffersNowhere()
    {
        var now = Now with { Style = RecipeStyle.None, Spice = RecipeSpice.None };

        Assert.Equal(RecipeDiffFields.None, RecipeDiff.Of(now with { Style = null, Spice = null }, now).Fields);
    }

    // An edited line is one difference, and a line added since counts though the old state has no line to mark.
    [Fact]
    public void Lines_CountTheLargerSide_AndMarkTheOldOnesWithoutAMatch()
    {
        var then = Now with { Ingredients = [Line(1, 100), Line(2, 250), Line(3, 300)], Steps = [Step("Chop."), Step("Serve.")] };

        var diff = RecipeDiff.Of(then, Now);

        Assert.Equal((1, 1), (diff.Ingredients, diff.Steps));
        Assert.Equal([false, true, false], diff.IngredientDiffers);
        Assert.Equal([false, false], diff.StepDiffers);
    }

    [Fact]
    public void AnotherOrder_IsNamedOnlyWhenNothingElseDiffers()
    {
        var then = Now with { Ingredients = [Line(2, 200), Line(1, 100), Line(3, 300)], Steps = [Step("Boil."), Step("Chop."), Step("Serve.")] };

        var diff = RecipeDiff.Of(then, Now);

        Assert.Equal(RecipeDiffFields.IngredientOrder | RecipeDiffFields.StepOrder, diff.Fields);
        Assert.Equal((0, 0), (diff.Ingredients, diff.Steps));
    }

    // A variation points at lines and steps by position: a new first line moves them without changing the variation.
    [Fact]
    public void Variation_ComparesWhatItPointsAt_NotThePosition()
    {
        var longer = Now with
        {
            Ingredients = [Line(9, 1), .. Now.Ingredients],
            Variations = [Now.Variations![0] with { Changes = [new(VariationChangeKind.LeaveOut, 3, null)] }],
        };

        Assert.Equal(0, RecipeDiff.Of(longer, longer).Variations);
        Assert.Equal(0, RecipeDiff.Of(Now, longer).Variations);
        Assert.Equal(1, RecipeDiff.Of(Now, Now with { Variations = [] }).Variations);
    }

    [Theory]
    [InlineData(RecipeDiffFields.Name)]
    [InlineData(RecipeDiffFields.Description)]
    [InlineData(RecipeDiffFields.Types)]
    [InlineData(RecipeDiffFields.Seasons)]
    [InlineData(RecipeDiffFields.Style)]
    [InlineData(RecipeDiffFields.Spice)]
    [InlineData(RecipeDiffFields.Yield)]
    [InlineData(RecipeDiffFields.ReadyIn)]
    [InlineData(RecipeDiffFields.Layout)]
    [InlineData(RecipeDiffFields.Language)]
    [InlineData(RecipeDiffFields.Source)]
    public void EachField_IsNamed(RecipeDiffFields field)
    {
        var then = field switch
        {
            RecipeDiffFields.Name => Now with { Name = "Stew" },
            RecipeDiffFields.Description => Now with { Description = null },
            RecipeDiffFields.Types => Now with { Types = RecipeTypes.Lunch },
            RecipeDiffFields.Seasons => Now with { Seasons = RecipeSeasons.Winter },
            RecipeDiffFields.Style => Now with { Style = RecipeStyle.Fancy },
            RecipeDiffFields.Spice => Now with { Spice = RecipeSpice.Hot },
            RecipeDiffFields.Yield => Now with { YieldUnit = YieldUnit.Pieces },
            RecipeDiffFields.ReadyIn => Now with { ReadyInMinutes = null },
            RecipeDiffFields.Layout => Now with { StepLayout = StepLayout.PrepFirst },
            RecipeDiffFields.Language => Now with { Language = "nl" },
            _ => Now with { SourceKind = SourceKind.Website, SourceName = "Soup site" },
        };

        Assert.Equal(field, RecipeDiff.Of(then, Now).Fields);
    }
}
