using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class IngredientGroupTests
{
    private static RecipeIngredientLine Line(string name, string? section) =>
        new(1, Unit.Gram, new IngredientName(1, null, null, name, null), section, null, false);

    [Fact]
    public void Of_StartsAGroupWhereTheSectionChanges_InTheAuthorsOrder()
    {
        RecipeIngredientLine[] lines = [Line("a", null), Line("b", null), Line("c", "Sauce"), Line("d", "Sauce"), Line("e", null)];

        var groups = IngredientGroup.Of(lines);

        Assert.Equal([null, "Sauce", null], groups.Select(group => group.Section));
        Assert.Equal([0, 2, 4], groups.Select(group => group.Start));
        Assert.Equal([2, 2, 1], groups.Select(group => group.Lines.Count));
        Assert.Equal("c", groups[1].Lines[0].Ingredient.NameEn);
    }

    [Fact]
    public void Of_NoLines_GivesNoGroups() =>
        Assert.Empty(IngredientGroup.Of([]));
}
