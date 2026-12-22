using System.Xml.Linq;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The offline gates of the client's pages (docs/features/connection.md): while the app is offline, every
/// server-only action is off and says why. The client has no component tests, so the markup is read as text:
/// each page named here carries its gate, and the reason text is in both resource files.
/// </summary>
public sealed class OfflineActionsMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Client, relative.Replace('/', Path.DirectorySeparatorChar)));

    // A whole server-only page: the reason shows instead of its content while offline.
    [Theory]
    [InlineData("Pages/WeekPage.razor", "Api")]
    [InlineData("Pages/GroupsPage.razor", "Api")]
    [InlineData("Pages/GroupPage.razor", "Api")]
    [InlineData("Pages/SwapsPage.razor", "Api")]
    [InlineData("Pages/FoodRulesPage.razor", "Api")]
    [InlineData("Pages/People.razor", "Api")]
    [InlineData("Pages/ContributedVariationPage.razor", "Api")]
    [InlineData("Pages/ImportPage.razor", "Api")]
    [InlineData("Pages/IngredientsPage.razor", "Api")]
    [InlineData("Scanning/ProductPage.razor", "Api")]
    [InlineData("Components/SignInForm.razor", "Api")]
    public void ServerPage_ShowsTheReasonInsteadOfItsContent(string file, string status)
    {
        var page = Read(file);

        Assert.Contains($"{status}.IsUnreachable", page, StringComparison.Ordinal);
        Assert.Contains("NeedsConnection", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Find_ShowsItsOwnReasonUpFront()
    {
        var page = Read("Pages/FindPage.razor");

        Assert.Contains("Api.IsUnreachable", page, StringComparison.Ordinal);
        Assert.Contains("FindNeedsConnection", page, StringComparison.Ordinal);
        Assert.Contains("HasSearch && !Api.IsUnreachable", page, StringComparison.Ordinal);
    }

    // FindPage gates its offline markup inline and has no Api.Changed subscription of its own, so the inherited
    // handler redraws the page on each change of the connection; without that the gate follows only the next tap.
    [Fact]
    public void SearchPage_OnApiChanged_RedrawsThePage()
    {
        var page = Read("Pages/RecipeSearchPage.cs");
        var handler = page[page.IndexOf("private void OnApiChanged()", StringComparison.Ordinal)..];

        Assert.Contains("InvokeAsync(StateHasChanged)", handler, StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_WrapsTheScannerInTheGate()
    {
        var page = Read("Scanning/ScanPage.razor");

        Assert.Contains("<OfflineGate>", page, StringComparison.Ordinal);
        Assert.Contains("BarcodeScanner", page, StringComparison.Ordinal);
    }

    // A server-only action on a mixed page: the control is aria-disabled while offline and its handler guards.
    [Theory]
    [InlineData("Pages/AccountPage.razor", "SignOutAsync")]
    [InlineData("Pages/AccountPage.razor", "SignOutEverywhereAsync")]
    [InlineData("Components/RecipeMoreMenu.razor", "ShareAsync")]
    [InlineData("Components/RecipeMoreMenu.razor", "PinAsync")]
    [InlineData("Components/RecipeAddMenu.razor", "WeekAsync")]
    [InlineData("Components/RecipeAddMenu.razor", "AddedAsync")]
    [InlineData("Components/ImportJobCards.razor", "RemoveAsync")]
    [InlineData("Components/VariationPicker.razor", "RemoveAsync")]
    [InlineData("Components/WeekMealForm.razor", "SaveAsync")]
    public void ServerAction_IsOffWithTheReason(string file, string handler)
    {
        var page = Read(file);

        Assert.Contains("Api.IsUnreachable", page, StringComparison.Ordinal);
        Assert.Contains("NeedsConnection", page, StringComparison.Ordinal);
        Assert.Contains(handler, page, StringComparison.Ordinal);
        Assert.Contains("aria-disabled", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Editor_DeleteBoxPhotoAndPublish_AreOff()
    {
        var basics = Read("Pages/Editor/EditBasics.razor");
        var steps = Read("Pages/Editor/EditSteps.razor");

        Assert.Contains("Busy || Api.IsUnreachable", basics, StringComparison.Ordinal);
        Assert.Contains("Editor.Box", basics, StringComparison.Ordinal);
        Assert.Contains("Api.IsUnreachable", steps, StringComparison.Ordinal);
        Assert.Contains("PublishAndCloseAsync", steps, StringComparison.Ordinal);
    }

    [Fact]
    public void StartScreen_EatingAndSettings_AreGated()
    {
        var list = Read("Pages/RecipeList.razor");
        var settings = Read("Pages/SettingsPage.razor");

        Assert.Contains("<OfflineGate>", list, StringComparison.Ordinal);
        Assert.Contains("EatingButton", list, StringComparison.Ordinal);
        Assert.Contains("<OfflineGate>", settings, StringComparison.Ordinal);
        Assert.Contains("ReminderSettings", settings, StringComparison.Ordinal);
        Assert.Contains("InviteSettings", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void TopBar_HasTheNoticeAndTheIcon()
    {
        var notice = Read("Layout/ConnectionNotice.razor");
        var icon = Read("Layout/ConnectionIcon.razor");
        var title = Read("Layout/AppTitle.razor");
        var layout = Read("Layout/MainLayout.razor");

        // The region is always in the page, with the @if inside it (UiTextTests checks this everywhere).
        Assert.Contains("role=\"status\"", notice, StringComparison.Ordinal);
        Assert.Contains("NotConnected", notice, StringComparison.Ordinal);
        Assert.Contains("account-button", icon, StringComparison.Ordinal);
        Assert.Contains("aria-label", icon, StringComparison.Ordinal);
        Assert.Contains("rsipe.focus", icon, StringComparison.Ordinal);
        Assert.Contains("ConnectionIcon", title, StringComparison.Ordinal);
        Assert.Contains("ConnectionNotice", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("RetryBanner", layout, StringComparison.Ordinal);
    }

    [Fact]
    public void ReasonTexts_AreInBothLanguages()
    {
        foreach (var language in new[] { "Strings.resx", "Strings.nl.resx" })
        {
            var root = XDocument.Load(Path.Combine(Client, "Resources", language)).Root!;
            var keys = root.Elements("data").Select(data => (string)data.Attribute("name")!).ToHashSet();

            Assert.Contains("NotConnected", keys);
            Assert.Contains("NeedsConnection", keys);
            Assert.Contains("OfflineWorks", keys);
            Assert.Contains("OfflineWaitingNone", keys);
            Assert.DoesNotContain("RetryBanner", keys);
        }
    }
}
