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

    // One element that only changes its class: a second one, or one drawn under a condition, is not announced.
    [Fact]
    public void SearchBar_HasOneStatusRegion()
    {
        var bar = Source("Components", "RecipeSearchBar.razor");

        Assert.Equal(2, bar.Split("role=\"status\"").Length);
        Assert.Contains("@(StatusShows ? \"note\" : \"visually-hidden\")\" role=\"status\"", bar, StringComparison.Ordinal);
    }
}
