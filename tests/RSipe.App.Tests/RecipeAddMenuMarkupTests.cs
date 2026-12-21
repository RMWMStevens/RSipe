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
        var topRow = Text("Components", "RecipeTopRow.razor");

        // One rule for both rows: no second parameter, and the caller passes nothing extra.
        Assert.DoesNotContain("CanAddVariation", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("CanAddVariation", topRow, StringComparison.Ordinal);
        Assert.Contains("CanAdd=\"@(!Recipe.IsMine)\"", topRow, StringComparison.Ordinal);

        var canAdd = menu.IndexOf("@if (CanAdd)", StringComparison.Ordinal);
        var row = menu.IndexOf("VariationAddMine", StringComparison.Ordinal);
        Assert.True(canAdd > 0 && row > canAdd);

        // Between the block's opening and the row there is no closing brace and no new @if: the row sits in the same
        // block as the bookmark row, under the same rule.
        var inside = menu[(canAdd + "@if (CanAdd)".Length)..row];
        Assert.DoesNotContain("}", inside, StringComparison.Ordinal);
        Assert.DoesNotContain("@if", inside, StringComparison.Ordinal);
        Assert.Contains("AddToMyRecipes", inside, StringComparison.Ordinal);
    }

    [Fact]
    public void TheVariationRow_LinksToTheVariationEditor_WithFromFindKept()
    {
        var menu = Text("Components", "RecipeAddMenu.razor");

        Assert.Contains("href=\"@VariationAddress\"", menu, StringComparison.Ordinal);
        Assert.Contains("private string VariationAddress => $\"recipes/{Id}/variations/new{RecipeText.WithFromFind(\"\", FromFind)}\";", menu, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePicker_HasNoAddButtonAnymore()
    {
        var picker = Text("Components", "VariationPicker.razor");

        Assert.DoesNotContain("variations/new", picker, StringComparison.Ordinal);
        Assert.DoesNotContain("VariationAddMine", picker, StringComparison.Ordinal);
    }
}
