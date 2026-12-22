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
        var fields = Text("wwwroot", "css", "editor-fields-and-notices.css");

        Assert.Matches(@"\.nutrition-toggle \{[^}]*min-height: 2\.75rem;", css);
        Assert.Matches(@"\.nutrition-toggle \{[^}]*border: 1px solid var\(--edge\);", css);
        Assert.Matches(@"\.info-button \{[^}]*width: 44px;", fields);
        Assert.Matches(@"\.info-button \{[^}]*height: 44px;", fields);
    }

    [Fact]
    public void TheInfoButton_ShowsTheNoteAndTheSource_WithItsStateAndName()
    {
        var markup = Text("Components", "NutritionBlock.razor");

        Assert.Contains("<InfoButton Open=\"_infoOpen\" Controls=\"@_infoId\" Label=\"@Food[\"NutritionInfoLabel\"]\"", markup, StringComparison.Ordinal);
        Assert.Contains(
            "class=\"info-button\" aria-expanded=\"@(Open ? \"true\" : \"false\")\" aria-controls=\"@Controls\" aria-label=\"@Label\"",
            Text("Components", "InfoButton.razor"),
            StringComparison.Ordinal);
        Assert.Contains("id=\"@_infoId\" class=\"nutrition-info-body\" hidden=\"@(!_infoOpen)\"", markup, StringComparison.Ordinal);
        // The note and the source sit inside the info body, after the values, not between them.
        var body = markup.IndexOf("class=\"nutrition-info-body\"", StringComparison.Ordinal);
        Assert.True(body > markup.IndexOf("class=\"nutrition-facts\"", StringComparison.Ordinal));
        Assert.Contains("NutritionNote", markup[body..], StringComparison.Ordinal);
        Assert.Contains("NutritionSource", markup[body..], StringComparison.Ordinal);
    }

    [Fact]
    public void Paper_ShowsTheBodyOpen_AndTheTitleAsText()
    {
        var print = Text("wwwroot", "css", "print.css");

        Assert.Matches(@"\.nutrition-body,\s*\.nutrition-body\[hidden\] \{[^}]*display: flex !important;", print);
        Assert.Matches(@"\.nutrition-info-body,\s*\.nutrition-info-body\[hidden\] \{[^}]*display: flex !important;", print);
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
