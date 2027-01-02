using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The switch for the recipe history, and where History shows (docs/features/recipe-history.md).</summary>
public sealed class RecipeHistoryClientTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void Switch_IsOffUntilTurnedOn_AndKeptOnTheDevice()
    {
        var storage = new FakeStorage();
        Assert.False(new HistoryChoice(storage).Shown);

        new HistoryChoice(storage).Shown = true;
        Assert.True(new HistoryChoice(storage).Shown);

        new HistoryChoice(storage).Shown = false;
        Assert.False(new HistoryChoice(storage).Shown);
    }

    [Fact]
    public void History_IsOffered_ForTheAuthorsRecipeOnTheServer_WithoutAWaitingSave()
    {
        var history = new HistoryChoice(new FakeStorage());
        var mine = RecipeKit.Details(3) with { IsMine = true };
        var kept = new DeviceRecipe { Id = 3, Form = null! };
        Assert.False(history.Offers(mine, null, admin: false));

        history.Shown = true;

        Assert.True(history.Offers(mine, null, admin: false));
        Assert.True(history.Offers(mine with { IsDraft = true }, kept, admin: false));
        Assert.False(history.Offers(mine with { IsMine = false }, null, admin: false));
        Assert.True(history.Offers(mine with { IsMine = false, IsDraft = false }, null, admin: true));
        Assert.False(history.Offers(mine with { IsMine = false, IsDraft = true }, null, admin: true));
        Assert.False(history.Offers(mine with { Id = -2 }, null, admin: false));
        kept.Queued = RecipeApiKit.Draft("Soup");
        Assert.False(history.Offers(mine, kept, admin: false));
        kept.Queued = null;
        kept.Problem = DeviceProblem.Gone;
        Assert.False(history.Offers(mine, kept, admin: false));
    }

    [Fact]
    public void MoreMenu_HasHistoryAfterPin_AndItIsOffWhileOffline()
    {
        var factory = Read("Components", "RecipeActionRowFactory.cs");
        var rows = Read("Components", "RecipeActionRows.razor");

        var pin = factory.IndexOf("new(\"pin\"", StringComparison.Ordinal);
        var history = factory.IndexOf("new(\"history\"", StringComparison.Ordinal);
        Assert.True(pin > 0 && history > pin, "History comes after Pin.");
        Assert.Contains("Href: historyAddress, NeedsConnection: true", factory, StringComparison.Ordinal);
        Assert.Contains("row.NeedsConnection && Api.IsUnreachable", rows, StringComparison.Ordinal);
        Assert.Contains("aria-disabled", rows, StringComparison.Ordinal);
        Assert.Contains("history.Offers(recipe, kept, admin)", factory, StringComparison.Ordinal);
        Assert.Contains("Recipe=\"Recipe\" Gone=\"Gone\" Admin=\"Admin\"", Read("Components", "RecipeTopRow.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_HasTheSwitch()
    {
        var page = Read("Pages", "SettingsPage.razor");

        Assert.Contains("role=\"switch\" aria-labelledby=\"history-title\" aria-describedby=\"history-help\" checked=\"@History.Shown\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Differences_NameTheFieldsAndCountTheRest_AndSameAsNowHasNothingToRestore()
    {
        var words = new EnglishWords();
        var same = new RecipeDiff(RecipeDiffFields.None, 0, 0, 0, [], [], []);
        var changed = new RecipeDiff(RecipeDiffFields.Name | RecipeDiffFields.StepOrder, 2, 1, 0, [], [], []);

        Assert.Equal("Same as now", HistoryText.Differences(words, same));
        Assert.Equal("Different from now: name, 2 ingredients, 1 step, order of the steps", HistoryText.Differences(words, changed));
        Assert.True(HistoryText.IsSame(same));
        Assert.False(HistoryText.IsSame(changed));
        Assert.False(HistoryText.IsSame(same with { Variations = 1 }));
    }

    [Theory]
    // The recipe page as it was: also with a variation picked, or opened from Find.
    [InlineData("http://localhost/app/recipes/3", "back")]
    [InlineData("http://localhost/app/recipes/3?variation=2", "back")]
    [InlineData("http://localhost/app/recipes/3?from=find", "back")]
    // Another recipe, or the history opened by its address.
    [InlineData("http://localhost/app/recipes/31", "replace recipes/3")]
    [InlineData(null, "replace recipes/3")]
    public void BackOrToAnyQuery_GivenTheEntryBefore_GoesBackToTheRecipeOrTakesItsPlace(string? previous, string expected)
    {
        var moves = new List<string>();

        new FakeNavigation(moves, "recipes/3/history").BackOrToAnyQuery("recipes/3", previous, () => moves.Add("back"));

        Assert.Equal([expected], moves);
    }

    // The editor's way back holds the guests marker in its address, and the recipe behind it says where it was opened from.
    [Fact]
    public void BackOrToAnyQuery_WithAQueryOnBothSides_GoesBackToTheRecipe()
    {
        var moves = new List<string>();

        new FakeNavigation(moves, "recipes/3/edit").BackOrToAnyQuery("recipes/3?meal=5", "http://localhost/app/recipes/3?from=week&meal=5", () => moves.Add("back"));

        Assert.Equal(["back"], moves);
    }

    [Theory]
    // The history, then the recipe page: back past both.
    [InlineData("http://localhost/app/recipes/3/history", "http://localhost/app/recipes/3", "go -1", "back")]
    // The recipe page was open with a variation picked.
    [InlineData("http://localhost/app/recipes/3/history", "http://localhost/app/recipes/3?variation=2", "go -1", "back")]
    // The history opened by its address.
    [InlineData("http://localhost/app/recipes/3/history", null, "go -1", "replace recipes/3")]
    // The version opened by its address.
    [InlineData(null, null, "replace recipes/3")]
    public async Task LeaveVersion_GivenTheEntriesBefore_LeavesNoHistoryBehindTheRecipe(string? first, string? second, params string[] expected)
    {
        var moves = new List<string>();
        var previous = first;

        await new FakeNavigation(moves, "recipes/3/history/1").LeaveVersionAsync(3, () => previous, () => moves.Add("back"), delta =>
        {
            moves.Add($"go {delta}");
            previous = second;
            return Task.FromResult(true);
        });

        Assert.Equal(expected, moves);
    }
}
