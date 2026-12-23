using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the season field, the suggestion and the filter group (docs/features/seasons.md). The client has no component
/// tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class SeasonMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheFold_IsAButtonWithItsState_AndOpensWithAPick()
    {
        var markup = Text("Components", "SeasonPicker.razor");

        Assert.Contains("<button type=\"button\" class=\"season-toggle\" aria-expanded=\"@(_open ? \"true\" : \"false\")\" aria-controls=\"season-chips\"", markup, StringComparison.Ordinal);
        Assert.Contains("id=\"season-chips\" role=\"group\" aria-label=\"@Text[\"SeasonLabel\"]\" hidden=\"@(!_open)\"", markup, StringComparison.Ordinal);
        Assert.Contains("if (Value != _shown && Value != RecipeSeasons.None)", markup, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFold_IsAtLeast44PixelsHigh()
    {
        var css = Text("wwwroot", "css", "search-and-recipe-page.css");

        Assert.Matches(@"\.season-toggle,\s*\.nutrition-toggle \{[^}]*min-height: 3\.25rem;", css);
    }

    [Fact]
    public void TheSuggestion_IsUnderTheFieldOfPage1_AndAboveTheMissingIngredientsOfPage3()
    {
        var basics = Text("Pages", "Editor", "EditBasics.razor");
        var steps = Text("Pages", "Editor", "EditSteps.razor");

        Assert.Matches(@"<SeasonPicker [^\n]*\s*<SeasonHint [^\n]*\s*</SeasonPicker>", basics);
        var hint = steps.IndexOf("<SeasonHint ", StringComparison.Ordinal);
        Assert.True(hint >= 0 && hint < steps.IndexOf("<MissingIngredients ", StringComparison.Ordinal));
        Assert.Contains("KeepsPlace />", steps[hint..], StringComparison.Ordinal);
    }

    [Fact]
    public void TheFilterGroup_ShowsOnlyWithASeasonOnTheListOrPicked()
    {
        var markup = Text("Components", "RecipeFilterPanel.razor");

        Assert.Matches(
            @"@if \(State\.Seasons != RecipeSeasons\.None \|\| \(PageRecipes\?\.Any\(recipe => recipe\.Seasons != RecipeSeasons\.None\) \?\? false\)\)\s*\{\s*<SeasonPicker ",
            markup);
    }
}
