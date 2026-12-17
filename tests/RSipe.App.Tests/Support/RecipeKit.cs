using RSipe.Lib.Recipes;

namespace RSipe.App.Tests.Support;

/// <summary>Builds the recipe a client test works with.</summary>
internal static class RecipeKit
{
    /// <summary>Returns a published recipe of the author "Cook", with no lines, steps or labels.</summary>
    public static RecipeDetails Details(int id, int version = 1, string name = "Soup", RecipeTranslated? translated = null) =>
        new(id, name, null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, true, "Cook", version, [], [], [], [], Translated: translated);
}
