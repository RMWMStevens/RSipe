using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The switch for the recipe history, and where History shows (docs/features/recipe-history.md).</summary>
public sealed class RecipeHistoryClientTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string File_(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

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
        Assert.False(history.Offers(mine, null));

        history.Shown = true;

        Assert.True(history.Offers(mine, null));
        Assert.True(history.Offers(mine with { IsDraft = true }, kept));
        Assert.False(history.Offers(mine with { IsMine = false }, null));
        Assert.False(history.Offers(mine with { Id = -2 }, null));
        kept.Queued = RecipeApiKit.Draft("Soup");
        Assert.False(history.Offers(mine, kept));
        kept.Queued = null;
        kept.Problem = DeviceProblem.Gone;
        Assert.False(history.Offers(mine, kept));
    }

    [Fact]
    public void MoreMenu_HasHistoryAfterPin_AndItIsOffWhileOffline()
    {
        var menu = File_("Components", "RecipeMoreMenu.razor");

        var pin = menu.IndexOf("Pinned ? \"Unpin\" : \"Pin\"", StringComparison.Ordinal);
        var history = menu.IndexOf("Text[\"History\"]", StringComparison.Ordinal);
        Assert.True(pin > 0 && history > pin, "History comes after Pin.");
        Assert.Contains("<a class=\"more-row\" href=\"@HistoryAddress\" aria-disabled=\"@(Api.IsUnreachable ? \"true\" : null)\"", menu, StringComparison.Ordinal);
        Assert.Contains("History.Offers(recipe, Device.Find(recipe.Id))", File_("Components", "RecipeTopRow.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_HasTheSwitch()
    {
        var page = File_("Pages", "SettingsPage.razor");

        Assert.Contains("role=\"switch\" aria-labelledby=\"history-title\" aria-describedby=\"history-help\" checked=\"@History.Shown\"", page, StringComparison.Ordinal);
    }
}
