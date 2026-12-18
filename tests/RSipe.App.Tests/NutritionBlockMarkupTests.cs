using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the nutrition block's markup and style (docs/features/nutrition.md). The client has no component tests, so the markup is
/// read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class NutritionBlockMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheFold_IsAButtonWithItsStateAndTheBodyItControls()
    {
        var markup = Text("Components", "NutritionBlock.razor");

        Assert.Contains("<button type=\"button\" class=\"nutrition-toggle\" aria-expanded=\"@(_open ? \"true\" : \"false\")\" aria-controls=\"@_bodyId\"", markup, StringComparison.Ordinal);
        Assert.Contains("id=\"@_bodyId\" class=\"nutrition-body\" hidden=\"@(!_open)\"", markup, StringComparison.Ordinal);
        Assert.Contains("role=\"group\" aria-label=\"@Food[\"NutritionLabel\"]\"", markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFold_IsAtLeast44PixelsHigh_WithTheEdgeOfTheOtherPills()
    {
        var css = Text("wwwroot", "css", "search-and-recipe-page.css");

        Assert.Matches(@"\.nutrition-toggle \{[^}]*min-height: 2\.75rem;", css);
        Assert.Matches(@"\.nutrition-toggle \{[^}]*border: 1px solid var\(--edge\);", css);
    }

    [Fact]
    public void Paper_ShowsTheBodyOpen_AndTheTitleAsText()
    {
        var print = Text("wwwroot", "css", "print.css");

        Assert.Matches(@"\.nutrition-body,\s*\.nutrition-body\[hidden\] \{[^}]*display: flex !important;", print);
        Assert.Matches(@"\.nutrition-toggle \{[^}]*display: none !important;", print);
        Assert.Contains("class=\"print-only nutrition-print-title\"", Text("Components", "NutritionBlock.razor"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Pages", "RecipePage.razor")]
    [InlineData("Components", "CookingIngredients.razor")]
    public void TheBlock_SitsRightAfterTheLabelRow_OnTheRecipePageAndInCookingMode(string folder, string file)
    {
        var markup = Text(folder, file);
        var row = markup.IndexOf("<RecipeLabelRow", StringComparison.Ordinal);
        var block = markup.IndexOf("<NutritionBlock", StringComparison.Ordinal);

        Assert.True(row > 0 && block > row);
        Assert.Equal(-1, markup.IndexOf("<NutritionBlock", block + 1, StringComparison.Ordinal));
        // Only the end of the label row's own line lies between the two.
        Assert.DoesNotContain("<", markup[(row + 1)..block].Replace("/>", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }
}
