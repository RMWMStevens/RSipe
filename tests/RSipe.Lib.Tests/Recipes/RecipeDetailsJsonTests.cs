using System.Text.Json;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeDetailsJsonTests
{
    [Fact]
    public void Read_AnAnswerWithoutTheVariationLists_GivesEmptyLists()
    {
        // What the release before variations sends: a client of this release must not meet a null list.
        const string Json = """{"id":1,"name":"Satay","ingredients":[],"steps":[]}""";

        var recipe = JsonSerializer.Deserialize(Json, RSipeJsonContext.Default.RecipeDetails)!;

        Assert.Empty(recipe.Variations);
        Assert.Empty(recipe.ContributedVariations);
    }
}
