using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the "Add a variation" row of the (+) menu and on the picker without its add button (docs/features/recipe-page.md,
/// docs/features/variations.md). The client has no component tests, so the markup is read as text. How it behaves in a
/// browser is checked on a running app.
/// </summary>
public sealed class RecipeAddMenuMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheVariationRow_SitsInTheCanAddBlock_WithTheBookmarkRow()
    {
        var menu = Text("Components", "RecipeAddMenu.razor");
        var factory = Text("Components", "RecipeActionRowFactory.cs");
        var topRow = Text("Components", "RecipeTopRow.razor");

        Assert.Contains("Recipe=\"Recipe\" Gone=\"Gone\"", topRow, StringComparison.Ordinal);
        Assert.Contains("RecipeActionRowFactory.Add", menu, StringComparison.Ordinal);

        var canAdd = factory.IndexOf("if (canAdd)", StringComparison.Ordinal);
        var row = factory.IndexOf("new(\"variation\"", StringComparison.Ordinal);
        Assert.True(canAdd > 0 && row > canAdd);

        // Between the block's opening and the row there is no closing brace and no new @if: the row sits in the same
        // block as the bookmark row, under the same rule.
        var inside = factory[(canAdd + "if (canAdd)".Length)..row];
        Assert.DoesNotContain("}", inside, StringComparison.Ordinal);
        Assert.DoesNotContain("@if", inside, StringComparison.Ordinal);
        Assert.Contains("AddToMyRecipes", inside, StringComparison.Ordinal);
    }

    [Fact]
    public void TheVariationRow_LinksToTheVariationEditor_WithFromKept()
    {
        var factory = Text("Components", "RecipeActionRowFactory.cs");

        Assert.Contains("recipes/{id}/variations/new", factory, StringComparison.Ordinal);
        Assert.Contains("RecipeText.WithFrom(\"\", from)", factory, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePicker_HasNoAddButton()
    {
        var picker = Text("Components", "VariationPicker.razor");

        Assert.DoesNotContain("variations/new", picker, StringComparison.Ordinal);
        Assert.DoesNotContain("Text[\"VariationAdd\"]", picker, StringComparison.Ordinal);
    }
}
