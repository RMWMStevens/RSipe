using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the style and spice tags, the new filters and the typo line (docs/features/more-filters.md). The client has no
/// component tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class TagMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void TheEditor_HasTheTwoOptionalPicksUnderSeason_AndTheQuestionUnderSpice()
    {
        var basics = Text("Pages", "Editor", "EditBasics.razor");

        var season = basics.IndexOf("<SeasonPicker ", StringComparison.Ordinal);
        var style = basics.IndexOf("<PickOne T=\"RecipeStyle\"", StringComparison.Ordinal);
        var spice = basics.IndexOf("<PickOne T=\"RecipeSpice\"", StringComparison.Ordinal);
        Assert.True(season >= 0 && season < style && style < spice);
        Assert.Matches(@"<PickOne T=""RecipeSpice""[^\n]*\s*<SpiceHint ", basics);
    }

    [Fact]
    public void TheQuestion_IsAlsoOnPage3_AfterTheSeasonSuggestion()
    {
        var steps = Text("Pages", "Editor", "EditSteps.razor");

        var season = steps.IndexOf("<SeasonHint ", StringComparison.Ordinal);
        var spice = steps.IndexOf("<SpiceHint ", StringComparison.Ordinal);
        Assert.True(season >= 0 && season < spice);
        Assert.True(spice < steps.IndexOf("<MissingIngredients ", StringComparison.Ordinal));
    }

    [Fact]
    public void TheSecondTapClearsThePick()
    {
        var picker = Text("Components", "PickOne.razor");
        var chip = Text("Components", "ToggleChip.razor");

        Assert.Contains("EqualityComparer<T>.Default.Equals(Value, picked) ? default : picked", picker, StringComparison.Ordinal);
        Assert.Contains("<ToggleChip ", picker, StringComparison.Ordinal);
        Assert.Contains("aria-pressed", chip, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTiles_ShowStyleAndSpiceOnThePageTheLoadingLookAndTheVersion()
    {
        var tiles = Text("Components", "RecipeTiles.razor");
        Assert.Contains("@if (Style != RecipeStyle.None)", tiles, StringComparison.Ordinal);
        Assert.Contains("@if (Spice != RecipeSpice.None)", tiles, StringComparison.Ordinal);
        Assert.Contains("Text[\"StyleLabel\"]", tiles, StringComparison.Ordinal);
        Assert.Contains("Text[\"SpiceLabel\"]", tiles, StringComparison.Ordinal);

        foreach (var page in new[] { ("Pages", "RecipePage.razor"), ("Components", "RecipeLoading.razor"), ("Components", "RecipeVersion.razor") })
        {
            var markup = Text(page.Item1, page.Item2);
            Assert.Contains("Style=\"", markup, StringComparison.Ordinal);
            Assert.Contains("Spice=\"", markup, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThePanel_HasTheNewFiltersInView_AndTheRestUnderOneFoldedRow()
    {
        var panel = Text("Components", "RecipeFilterPanel.razor");

        Assert.Contains("<PickOne T=\"RecipeSpice\"", panel, StringComparison.Ordinal);
        Assert.Contains("<PickOne T=\"RecipeStyle\"", panel, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"@Id\"", Text("Components", "FoldRow.razor"), StringComparison.Ordinal);
        Assert.Contains("Text[\"MoreFiltersOn\", MoreCount]", panel, StringComparison.Ordinal);
        var more = panel.IndexOf("<FoldRow Id=\"more-filters\"", StringComparison.Ordinal);
        Assert.True(more > panel.IndexOf("<PickOne T=\"RecipeStyle\"", StringComparison.Ordinal));
        Assert.Contains("RatingChip(3)", panel[more..], StringComparison.Ordinal);
        Assert.Contains("LastCookedChip(LastCooked.NotInFourWeeks)", panel[more..], StringComparison.Ordinal);
        Assert.Contains("LastCookedChip(LastCooked.Never)", panel[more..], StringComparison.Ordinal);
        Assert.Contains("<SeasonPicker ", panel[more..], StringComparison.Ordinal);
        Assert.Contains("FilterSource", panel[more..], StringComparison.Ordinal);
        Assert.Contains("StatusChip(RecipeStatus.Any", panel[more..], StringComparison.Ordinal);
    }

    [Fact]
    public void TheFold_IsOpenWhenTheSheetOpensWithOneOfItsFiltersOn()
    {
        var panel = Text("Components", "RecipeFilterPanel.razor");

        Assert.Contains("_moreOpen = MoreCount > 0;", panel, StringComparison.Ordinal);
    }

    [Fact]
    public void Quick_SetsThirtyMinutesAndClearsTheShortest_AndLooksPressedOnlyAtThatRange()
    {
        var slider = Text("Components", "ReadySlider.razor");

        Assert.Contains("private bool QuickOn => Min is null && Max == ReadySteps.QuickMinutes;", slider, StringComparison.Ordinal);
        Assert.Contains("Changed.InvokeAsync(QuickOn ? (null, null) : (null, ReadySteps.QuickMinutes))", slider, StringComparison.Ordinal);
        Assert.Contains("<ToggleChip Label=\"@Text[\"Quick\"]\" On=\"QuickOn\"", slider, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSearchBar_HasAChipPerNewFilter_AndOneStatusRegionForTheTypoLine()
    {
        var bar = Text("Components", "RecipeSearchBar.razor");

        Assert.Contains("State.SpiceMax != RecipeSpice.None", bar, StringComparison.Ordinal);
        Assert.Contains("State.Style != RecipeStyle.None", bar, StringComparison.Ordinal);
        Assert.Contains("State.RatingMin is { } stars", bar, StringComparison.Ordinal);
        Assert.Contains("foreach (var source in State.Sources)", bar, StringComparison.Ordinal);
        Assert.Contains("State.LastCooked != LastCooked.Any", bar, StringComparison.Ordinal);
        Assert.Equal(2, bar.Split("role=\"status\"").Length);
        Assert.Contains("State.Corrections.Count > 0", bar, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Strings.resx", "CookedStrings.resx")]
    [InlineData("Strings.nl.resx", "CookedStrings.nl.resx")]
    public void TheCookedTexts_NameTheLastCookedFilter(string strings, string cooked)
    {
        var name = ResourceTexts.Read(strings)["LastCookedField"];
        var texts = ResourceTexts.Read(cooked);
        // The filter is named in the detail behind the (i), so this test reads the More keys.
        foreach (var key in (string[])["KeptLineMore", "RememberHelpMore"])
        {
            Assert.Contains(name, texts[key], StringComparison.Ordinal);
        }
    }
}
