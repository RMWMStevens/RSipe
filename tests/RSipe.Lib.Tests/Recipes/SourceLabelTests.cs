using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class SourceLabelTests
{
    [Theory]
    [InlineData(SourceKind.Website, "Example Kitchen", null, "Example Kitchen")]
    [InlineData(SourceKind.Product, "Choco Spread", "Acme", "Acme · Choco Spread")]
    [InlineData(SourceKind.Product, null, "Acme", "Acme")]
    [InlineData(SourceKind.Website, null, null, "")]
    public void Of_GivesTheSiteOrTheBrandWithTheProduct(SourceKind kind, string? name, string? brand, string expected)
    {
        var recipe = new RecipeDetails(1, "Satay", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
            kind, name, brand, null, false, false, null, 1, [], [], [], []);

        Assert.Equal(expected, SourceLabel.Of(recipe));
    }
}
