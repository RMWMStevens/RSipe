using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the Full screen button and the install banner (docs/features/cooking-mode.md, docs/features/install-banner.md).
/// The client has no component tests, so the markup is read as text; js/app.js has its own tests in tests/js.
/// </summary>
public sealed class BrowserBarsTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    // R4: the button is a toggle with a name, in cooking mode's top row, and shows only when the browser can do it.
    [Fact]
    public void FullScreenButton_IsAToggleWithAName_InCookingModesTopRow()
    {
        var button = Read("Components", "FullScreenButton.razor");

        Assert.Contains("@if (_available)", button, StringComparison.Ordinal);
        Assert.Contains("aria-pressed=", button, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@Text[\"CookingFullScreen\"]\"", button, StringComparison.Ordinal);
        Assert.Contains("class=\"round-button\"", button, StringComparison.Ordinal);
        Assert.Contains("rsipe.fullscreen.release", button, StringComparison.Ordinal);

        var topBar = Read("Components", "CookingTopBar.razor");
        var top = topBar[topBar.IndexOf("class=\"cook-top\"", StringComparison.Ordinal)..];
        Assert.Contains("<FullScreenButton />", top[..top.IndexOf("@code", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("<CookingTopBar ", Read("Pages", "CookingPage.razor"), StringComparison.Ordinal);
    }

    // R5: the banner sits in the layout, after the update banner, with a close button and a status region that is always in the page.
    [Fact]
    public void InstallBanner_IsInTheLayout_WithACloseButton_AndAnAlwaysPresentStatusRegion()
    {
        var layout = Read("Layout", "MainLayout.razor");
        Assert.True(layout.IndexOf("<UpdateBanner />", StringComparison.Ordinal) < layout.IndexOf("<InstallBanner />", StringComparison.Ordinal));

        var banner = Read("Layout", "InstallBanner.razor");
        Assert.Contains("<div role=\"status\" class=\"install-region\" tabindex=\"-1\" @ref=\"_region\">", banner, StringComparison.Ordinal);
        // The focus goes to the region before the button that has it is removed.
        Assert.Contains("_region.FocusAsync()", banner, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"@Text[\"InstallBannerClose\"]\"", banner, StringComparison.Ordinal);
        Assert.Contains("rsipe.install.subscribe", banner, StringComparison.Ordinal);
        // Only the Install button depends on the browser's own dialog.
        Assert.Contains("@if (_offer == \"prompt\")", banner, StringComparison.Ordinal);
    }

    // The update indication (docs/features/app-updates.md): the "updating" and "updated" bars are text in the update banner's status region, in its colours, and a new
    // version replaces them. The start shell's second caption pair is the one the page shows after a reload for an update.
    [Fact]
    public void UpdateBars_AreTextInTheStatusRegion_AndTheShellHasAnUpdatingCaption()
    {
        var banner = Read("Layout", "UpdateBanner.razor");
        var region = banner[..banner.IndexOf("@code", StringComparison.Ordinal)];
        Assert.Contains("<div role=\"status\" class=\"update-region\" tabindex=\"-1\" @ref=\"_region\">", region, StringComparison.Ordinal);
        Assert.Contains("<p class=\"banner banner-update banner-notice\">", region, StringComparison.Ordinal);
        Assert.DoesNotContain("<button", region[..region.IndexOf("else if (_updateReady)", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("public void OnUpdateNotice(string kind)", banner, StringComparison.Ordinal);

        var shell = Read("wwwroot", "index.html");
        Assert.Contains("<span class=\"start-updating\" lang=\"nl\">Wordt bijgewerkt…</span>", shell, StringComparison.Ordinal);
        Assert.Contains("<span class=\"start-updating\" lang=\"en\">Updating…</span>", shell, StringComparison.Ordinal);
    }

    // The words exist in English and Dutch.
    [Theory]
    [InlineData("CookingFullScreen")]
    [InlineData("InstallBannerPrompt")]
    [InlineData("InstallBannerMenu")]
    [InlineData("InstallBannerInstall")]
    [InlineData("InstallBannerClose")]
    [InlineData("UpdateBarUpdating")]
    [InlineData("UpdateBarUpdated")]
    public void Words_ExistInBothLanguages(string name)
    {
        foreach (var file in new[] { "Strings.resx", "Strings.nl.resx" })
        {
            Assert.Contains($"<data name=\"{name}\"", Read("Resources", file), StringComparison.Ordinal);
        }
    }
}
