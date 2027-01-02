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

    // A whole server-only page: the gate hides its content while offline, and the page loads again what failed.
    [Theory]
    [InlineData("Pages/WeekPage.razor")]
    [InlineData("Pages/AtHomePage.razor")]
    [InlineData("Pages/GroupsPage.razor")]
    [InlineData("Pages/GroupPage.razor")]
    [InlineData("Pages/SwapsPage.razor")]
    [InlineData("Pages/FoodRulesPage.razor")]
    [InlineData("Pages/People.razor")]
    [InlineData("Pages/ContributedVariationPage.razor")]
    [InlineData("Pages/IngredientsPage.razor")]
    [InlineData("Pages/ImportJobPage.razor")]
    [InlineData("Scanning/ProductPage.razor")]
    [InlineData("Pages/TranslationPage.razor")]
    [InlineData("Pages/OffersPage.razor")]
    [InlineData("Pages/StatisticsPage.razor")]
    public void ServerPage_IsInTheGate_AndLoadsAgain(string file)
    {
        var page = Read(file);

        Assert.Contains("<OfflineGate OnBack=\"OnBackAsync\">", page, StringComparison.Ordinal);
        Assert.Contains("</OfflineGate>", page, StringComparison.Ordinal);
    }

    // It loads nothing when it opens.
    [Fact]
    public void SignInForm_IsInTheGate()
    {
        Assert.Contains("<OfflineGate Inline=\"true\">", Read("Components/SignInForm.razor"), StringComparison.Ordinal);
    }

    // Pasted text is read on the device, so only the link and photo panels are gated, and their Import is off.
    [Fact]
    public void Import_OnlyTheTextTabWorksOffline()
    {
        var page = Read("Pages/ImportPage.razor");
        var photo = page.IndexOf("id=\"panel-photo\"", StringComparison.Ordinal);
        var text = page.IndexOf("id=\"panel-text\"", StringComparison.Ordinal);
        var link = page.IndexOf("id=\"panel-link\"", StringComparison.Ordinal);
        var submit = page.IndexOf("type=\"submit\"", StringComparison.Ordinal);

        Assert.Contains("<OfflineGate Inline=\"true\" ReasonId=\"import-photo-offline\">", page[photo..text], StringComparison.Ordinal);
        Assert.DoesNotContain("OfflineGate", page[text..link], StringComparison.Ordinal);
        Assert.Contains("<OfflineGate Inline=\"true\" ReasonId=\"import-link-offline\">", page[link..submit], StringComparison.Ordinal);
        Assert.DoesNotContain("OfflineGate", page[..photo], StringComparison.Ordinal);
        Assert.Contains("aria-disabled=\"@(_busy || TabIsOff ? \"true\" : null)\"", page, StringComparison.Ordinal);
        Assert.Contains("if (_busy || TabIsOff)", page, StringComparison.Ordinal);
    }

    // The content stays in the page, hidden, so what was typed is there again. The wrapper's display rule
    // must not beat the hidden attribute.
    [Fact]
    public void Gate_HidesItsContent()
    {
        var gate = Read("Components/OfflineGate.razor");

        Assert.Contains("hidden=\"@Api.IsUnreachable\"", gate, StringComparison.Ordinal);
        Assert.Contains("NeedsConnection", gate, StringComparison.Ordinal);
        Assert.Contains(".offline-gate:not([hidden])", Read("wwwroot/css/app.css"), StringComparison.Ordinal);
        // "Try again" leaves with the focus on it: the page title takes it when nothing else has, else the Back link.
        Assert.Contains("\"rsipe.focusIfLost\", \"h1[tabindex]\"", gate, StringComparison.Ordinal);
        Assert.Contains("\"rsipe.focusIfLost\", \".back-link\"", gate, StringComparison.Ordinal);
    }

    [Fact]
    public void Gate_TryAgain_IsOffWhileItChecks_AndSaysWhenItFailed()
    {
        var gate = Read("Components/OfflineGate.razor");

        Assert.Contains("aria-disabled=\"@(_checking ? \"true\" : null)\" @onclick=\"TryAgainAsync\"", gate, StringComparison.Ordinal);
        Assert.Contains("if (_checking)", gate, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">@(_failed ? Text[\"StillNoConnection\"].Value : null)", gate, StringComparison.Ordinal);
    }

    [Fact]
    public void Find_ShowsItsOwnReasonUpFront()
    {
        var page = Read("Pages/FindPage.razor");

        Assert.Contains("<OfflineGate Reason=\"@Text[\"FindNeedsConnection\"]\" Inline=\"true\">", page, StringComparison.Ordinal);
        Assert.Contains("HasSearch && !Api.IsUnreachable", page, StringComparison.Ordinal);
    }

    // FindPage's header goes offline inline and has no Api.Changed subscription of its own, so the inherited
    // handler redraws the page on each change of the connection; without that the header follows only the next tap.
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

        // Removed, not hidden: the scanner holds the camera.
        Assert.Contains("<OfflineGate Remove=\"true\">", page, StringComparison.Ordinal);
        Assert.Contains("BarcodeScanner", page, StringComparison.Ordinal);
    }

    // The two ways to the correction page: the author's menu row, off while offline, and "Improve" under a translated recipe.
    [Fact]
    public void TranslationLinks_KeepThePagesQuery_AndTheMenuRowIsOffOffline()
    {
        var factory = Read("Components/RecipeActionRowFactory.cs");
        var rows = Read("Components/RecipeActionRows.razor");
        var menu = Read("Components/RecipeMoreMenu.razor");
        var column = Read("Components/RecipeActionColumn.razor");

        Assert.Contains("Href: $\"recipes/{id}/translation/{translationLanguage}{query}\", NeedsConnection: true", factory, StringComparison.Ordinal);
        Assert.Contains("row.NeedsConnection && Api.IsUnreachable", rows, StringComparison.Ordinal);
        Assert.Contains("NavigateTo(href, new NavigationOptions { ReplaceHistoryEntry = true })", menu, StringComparison.Ordinal);
        Assert.Contains("@onclick:preventDefault=\"@(Menu || off)\"", rows, StringComparison.Ordinal);
        Assert.DoesNotContain("NavigateTo(href);", column, StringComparison.Ordinal);

        var notice = Read("Components/TranslationNotice.razor");
        Assert.Contains("$\"recipes/{Source.Id}/translation/{RecipeText.Language}{new Uri(Navigation.Uri).Query}\"", notice, StringComparison.Ordinal);
    }

    // A server-only action on a mixed page: the control is aria-disabled while offline and its handler guards.
    [Theory]
    [InlineData("Pages/AccountPage.razor", "SignOutAsync")]
    [InlineData("Pages/AccountPage.razor", "SignOutEverywhereAsync")]
    [InlineData("Pages/DeleteAccount.razor", "DeleteAsync")]
    [InlineData("Components/EatingButton.razor", "OnClick")]
    [InlineData("Components/ImportJobCards.razor", "RemoveAsync")]
    [InlineData("Components/VariationPicker.razor", "RemoveAsync")]
    [InlineData("Components/WeekMealForm.razor", "SaveAsync")]
    [InlineData("Components/ReplacedNotice.razor", "CloseAsync")]
    [InlineData("Components/RecipeRatingSection.razor", "SaveAsync")]
    [InlineData("Components/RecipeRatingSection.razor", "RemoveAsync")]
    [InlineData("Components/CookedButton.razor", "OpenAsync")]
    [InlineData("Components/CookedButton.razor", "SaveAsync")]
    public void ServerAction_IsOffWithTheReason(string file, string handler)
    {
        var page = Read(file);

        Assert.Contains("Api.IsUnreachable", page, StringComparison.Ordinal);
        Assert.Contains("NeedsConnection", page, StringComparison.Ordinal);
        Assert.Contains(handler, page, StringComparison.Ordinal);
        Assert.Contains("aria-disabled", page, StringComparison.Ordinal);
    }

    [Fact]
    public void RecipeActions_ShareOneOfflineGate_AndOneReasonInTheWideColumn()
    {
        var factory = Read("Components/RecipeActionRowFactory.cs");
        var rows = Read("Components/RecipeActionRows.razor");
        var column = Read("Components/RecipeActionColumn.razor");
        var cook = Read("Components/RecipeCookActions.razor");
        var button = Read("Components/CookedButton.razor");

        Assert.Contains("NeedsConnection: true", factory, StringComparison.Ordinal);
        Assert.Contains("row.NeedsConnection && Api.IsUnreachable", rows, StringComparison.Ordinal);
        Assert.Contains("if (row.NeedsConnection && Api.IsUnreachable)", rows, StringComparison.Ordinal);
        Assert.Contains("aria-disabled", rows, StringComparison.Ordinal);
        Assert.Contains("ShowOfflineReason=\"false\"", column, StringComparison.Ordinal);
        Assert.Contains("id=\"@OfflineId\"", column, StringComparison.Ordinal);
        Assert.DoesNotContain("SuppressOfflineReason", cook + button, StringComparison.Ordinal);
        Assert.Contains("OfflineReasonId=\"@(Wide ? \"wide-actions-offline\" : null)\"", cook, StringComparison.Ordinal);
        Assert.Contains("Api.IsUnreachable && OfflineReasonId is null", button, StringComparison.Ordinal);
    }

    [Fact]
    public void Editor_DeleteBoxPhotoAndPublish_AreOff()
    {
        var basics = Read("Pages/Editor/EditBasics.razor");
        var steps = Read("Pages/Editor/EditSteps.razor");

        // The bin stays on for a recipe that only this device has.
        Assert.Contains("Api.IsUnreachable && !IsDeviceOnly", basics, StringComparison.Ordinal);
        Assert.Contains("_deleting || Api.IsUnreachable", basics, StringComparison.Ordinal);
        Assert.Contains("Editor.Box", basics, StringComparison.Ordinal);
        Assert.Contains("Api.IsUnreachable", steps, StringComparison.Ordinal);
        Assert.Contains("PublishAndCloseAsync", steps, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_AreGated()
    {
        var settings = Read("Pages/SettingsPage.razor");

        Assert.Contains("<OfflineGate Remove=\"true\" Inline=\"true\">", settings, StringComparison.Ordinal);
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
            Assert.Contains("StillNoConnection", keys);
            Assert.Contains("OfflineWorks", keys);
            Assert.Contains("OfflineWaitingNone", keys);
            Assert.DoesNotContain("RetryBanner", keys);
        }
    }
}
