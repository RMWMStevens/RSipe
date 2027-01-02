using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The markup of the header of the start screen and of Find, read as text: the project has no component test host, so a rule
/// that the markup must keep is checked here (docs/features/pins-and-views.md).
/// </summary>
public sealed class ListHeaderMarkupTests
{
    private static string Source(params string[] path) =>
        File.ReadAllText(Path.Combine([Repository.Root(), "src", "RSipe.Client", .. path]));

    [Fact]
    public void Home_OwnerButton_IsNamedAfterTheValueAndHidesTheDots()
    {
        var home = Source("Pages", "RecipeList.razor");

        Assert.Contains("aria-label=\"@Text[\"OwnerButton\", OwnerName(Picked)]\" @onclick=\"NextOwner\"", home, StringComparison.Ordinal);
        Assert.Contains("<span class=\"owner-dots\" aria-hidden=\"true\">", home, StringComparison.Ordinal);
        Assert.Contains("Owner.Value = RecipeOwnerFilter.Next(Picked)", home, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("RecipeList.razor")]
    [InlineData("FindPage.razor")]
    public void Title_TakesTheFocus_AndHoldsTheCount(string page)
    {
        var source = Source("Pages", page);

        Assert.Contains("class=\"list-title @TitleClass\" tabindex=\"-1\" @ref=\"Title\"", source, StringComparison.Ordinal);
        Assert.Contains("<span class=\"title-count\">", source, StringComparison.Ordinal);
    }

    [Fact]
    public void StatusGroup_ShowsOnlyOnTheStartScreen_WithADraftOrWhileOn()
    {
        var panel = Source("Components", "RecipeFilterPanel.razor");

        Assert.Contains("@if (State.Scope == RecipeScope.Home && (State.Status != RecipeStatus.Any || (PageRecipes?.Any(recipe => recipe.IsDraft) ?? false)))", panel, StringComparison.Ordinal);
    }

    [Fact]
    public void Home_RecipesOnlyOnTheDevice_AreSearchedAndCounted()
    {
        var home = Source("Pages", "RecipeList.razor");

        Assert.Contains("RecipeLocalSearch.OnDeviceOnly(onlyHere, Search.Query, Search.Failed)", home, StringComparison.Ordinal);
        Assert.Contains("Search.TitleCount(matches.Count + newOnes.Count)", home, StringComparison.Ordinal);
        Assert.Contains("var shownCount = ResultCount + newOnes.Count;", home, StringComparison.Ordinal);
        Assert.Contains("PageRecipes=\"[.. Store.Recipes ?? [], .. onlyHere]\"", home, StringComparison.Ordinal);
        Assert.Equal(5, home.Split("@NewOnesRow(newOnes, unsentIds)", StringSplitOptions.None).Length - 1);
        Assert.Equal(1, home.Split("Recipes=\"newOnes\"", StringSplitOptions.None).Length - 1);
    }

    // The status line says why the count is 0; the page says it only while the line can't.
    [Theory]
    [InlineData("RecipeList.razor")]
    [InlineData("FindPage.razor")]
    public void ChoiceThatHidesEveryResult_IsSaidOnce(string page)
    {
        var source = Source("Pages", page);

        Assert.Contains("NoneText=\"@hidden\"", source, StringComparison.Ordinal);
        Assert.Contains("@if (hidden is not null && ResultCount != 0)", source, StringComparison.Ordinal);
        Assert.Contains("var none = NoneText ?? Text[\"NoRecipesMatch\"].Value;", Source("Components", "RecipeSearchBar.razor"), StringComparison.Ordinal);
    }

    // The typo line never stands alone over an empty result, and a failure beats an older answer's line.
    [Fact]
    public void StatusText_ChecksFailureThenNoResults_BeforeTheTypoLineAlone()
    {
        var bar = Source("Components", "RecipeSearchBar.razor");
        var status = bar.IndexOf("private string StatusText", StringComparison.Ordinal);
        var failed = bar.IndexOf("if (State.Failed)", status, StringComparison.Ordinal);
        var none = bar.IndexOf("if (ResultCount == 0)", status, StringComparison.Ordinal);
        var typo = bar.IndexOf("if (State.Corrections.Count > 0)", status, StringComparison.Ordinal);

        Assert.True(status >= 0 && failed > status && none > failed && typo > none);
    }

    // One element that only changes its class: a second one, or one drawn under a condition, is not announced.
    [Fact]
    public void SearchBar_HasOneStatusRegion()
    {
        var bar = Source("Components", "RecipeSearchBar.razor");

        Assert.Equal(2, bar.Split("role=\"status\"").Length);
        Assert.Contains("@(StatusShows ? \"note\" : \"visually-hidden\")\" role=\"status\"", bar, StringComparison.Ordinal);
    }
}
