using System.Text.RegularExpressions;
using System.Xml.Linq;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>
/// The .NET side of the phone's Back (docs/features/back-and-quitting.md): where the ways back and the main places move
/// the history, the "Ask before quitting" choice, and the markup of the pages that show it. The history itself is moved
/// by js/app.js (tests/js/app-back.test.mjs) and checked on a running app.
/// </summary>
public sealed partial class BackAndQuittingTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(string path) => File.ReadAllText(Path.Combine(Client, path)).ReplaceLineEndings("\n");

    [Theory]
    // Entries above the start screen: the script goes back over them.
    [InlineData(true, "home")]
    // None, such as the start screen itself in a browser tab: the start screen takes this entry's place, never a new one.
    [InlineData(false, "home", "replace ")]
    public void BackOrTo_GivenTheStartScreen_NeverAddsAnEntry(bool above, params string[] expected)
    {
        var moves = new List<string>();

        new FakeNavigation(moves, "recipes/7").BackOrTo("", () => null, () => moves.Add("back"), () =>
        {
            moves.Add("home");
            return above;
        });

        Assert.Equal(expected, moves);
    }

    [Theory]
    [InlineData("http://localhost/app/week", "back")]
    // Another page before, or none that is known: the address takes this entry's place.
    [InlineData("http://localhost/app/", "replace week")]
    [InlineData(null, "replace week")]
    public void BackOrTo_GivenAnotherPage_GoesBackToItOrReplaces(string? previous, string expected)
    {
        var moves = new List<string>();

        new FakeNavigation(moves, "recipes/7").BackOrTo("week", () => previous, () => moves.Add("back"), () => true);

        Assert.Equal([expected], moves);
    }

    [Theory]
    [InlineData(true, "leave", "push shopping")]
    // A second tap while the first move is on its way does nothing.
    [InlineData(false, "leave")]
    public async Task GoToPlace_LeavesTheEntriesAboveTheStartScreenFirst(bool moved, params string[] expected)
    {
        var moves = new List<string>();

        await new FakeNavigation(moves, "recipes/7").GoToPlaceAsync("shopping", () =>
        {
            moves.Add("leave");
            return Task.FromResult(moved);
        });

        Assert.Equal(expected, moves);
    }

    [Theory]
    [InlineData("Layout/WeekButton.razor", "week")]
    [InlineData("Layout/ShoppingButton.razor", "shopping")]
    [InlineData("Layout/AccountButton.razor", "account")]
    [InlineData("Layout/TabBar.razor", "recipes/new")]
    public void TabsAndTopBarButtons_OpenTheirPlaceOnTheStartScreen(string file, string place)
    {
        var markup = Read(file);

        Assert.Contains($"href=\"{place}\"", markup, StringComparison.Ordinal);
        Assert.Contains($"@onclick='() => Navigation.GoToPlaceAsync(\"{place}\")' @onclick:preventDefault", markup, StringComparison.Ordinal);
    }

    // A plain link to the start screen would put it in the history a second time.
    [Fact]
    public void StartScreenLinks_InEveryPage_NeverPushAnEntry()
    {
        var plain = Repository.SourceFiles("src/RSipe.Client")
            .Where(file => file.EndsWith(".razor", StringComparison.Ordinal))
            .SelectMany(file => HomeLink().Matches(File.ReadAllText(Path.Combine(Repository.Root(), file)))
                .Where(match => !match.Value.Contains("@onclick:preventDefault", StringComparison.Ordinal))
                .Select(match => $"{file}: {match.Value}"));

        Assert.Empty(plain);
    }

    [Fact]
    public void QuitChoice_IsOnUntilTurnedOff_AndKeptOnTheDevice()
    {
        var storage = new FakeStorage();
        Assert.True(new QuitChoice(storage).Asks);

        new QuitChoice(storage).Asks = false;

        Assert.Equal("off", storage.Get("rsipe.quit"));
        Assert.False(new QuitChoice(storage).Asks);

        new QuitChoice(storage).Asks = true;
        Assert.True(new QuitChoice(storage).Asks);
    }

    [Fact]
    public void Settings_HasTheQuitSwitchUnderNavigation()
    {
        var settings = Read("Pages/SettingsPage.razor");
        var navigation = settings.IndexOf("Text[\"Navigation", StringComparison.Ordinal);
        var quit = settings.IndexOf("Text[\"AskBeforeQuit\"]", StringComparison.Ordinal);

        Assert.True(navigation >= 0 && quit > navigation);
        Assert.Contains("Text[\"AskBeforeQuitHelp\"]", settings, StringComparison.Ordinal);
        Assert.Contains("Quit.Asks", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void AccountPage_SaysAdminAfterTheName_AndKeepsTheAdminRowsInTheirOwnCard()
    {
        var page = Read("Pages/AccountPage.razor");

        Assert.Contains("<span class=\"account-role\">@Text[\"AdminAfterName\"]</span>", page, StringComparison.Ordinal);
        Assert.DoesNotContain("RoleMember", page, StringComparison.Ordinal);

        var heading = page.IndexOf("<h2 class=\"set-head\">@Text[\"AdminTitle\"]</h2>", StringComparison.Ordinal);
        Assert.True(heading >= 0);
        foreach (var row in new[] { "href=\"people\"", "href=\"swaps\"", "href=\"ingredients\"" })
        {
            var at = page.IndexOf(row, StringComparison.Ordinal);
            Assert.True(at > heading, $"{row} stands under the Admin heading.");
        }
    }

    [Theory]
    [InlineData("week", "week")]
    [InlineData("shopping", "shopping")]
    [InlineData("at-home", "week/at-home")]
    [InlineData("find", "find")]
    [InlineData("ingredients", "ingredients")]
    [InlineData("elsewhere", "")]
    [InlineData(null, "")]
    public void From_NamesThePageBackGoesTo(string? from, string page) =>
        Assert.Equal(page, RecipeText.PageOf(RecipeText.KnownFrom(from)));

    [Fact]
    public void WeekPlanAndShoppingList_SayWhereTheRecipeWasOpenedFrom()
    {
        Assert.Contains("RecipeText.WithFrom(\"\", \"week\")", Read("Components/WeekMealRow.razor"), StringComparison.Ordinal);
        Assert.Contains("RecipeText.WithFrom(\"\", \"shopping\")", Read("Pages/ShoppingPage.razor"), StringComparison.Ordinal);

        var row = Read("Components/RecipeTopRow.razor");
        Assert.Contains("\"week\" => Text[\"WeekTitle\"]", row, StringComparison.Ordinal);
        Assert.Contains("\"shopping\" => Text[\"ShoppingTitle\"]", row, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Resources/Strings.resx")]
    [InlineData("Resources/Strings.nl.resx")]
    public void NewTexts_AreShort(string file)
    {
        var values = XDocument.Load(Path.Combine(Client, file)).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!);

        foreach (var key in new[] { "AskBeforeQuit", "AskBeforeQuitHelp", "PressBackToQuit", "SwipeToLeave", "AdminTitle", "AdminAfterName" })
        {
            Assert.InRange(values[key].Length, 1, 80);
        }
    }

    [Fact]
    public void ContributedVariation_BackAndClose_IgnoreTheRecipesQuery()
    {
        var page = Read("Pages/ContributedVariationPage.razor");

        Assert.Contains("<BackLink Href=\"@RecipeAddress\" AnyQuery=\"true\" />", page, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"() => Navigation.BackOrToAnyQuery(RecipeAddress)\"", page, StringComparison.Ordinal);
    }

    [GeneratedRegex("<a [^>]*href=\"\"(?:=>|[^>])*>")]
    private static partial Regex HomeLink();
}
