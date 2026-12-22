using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the Settings page's markup and texts (docs/features/settings.md): the language and the theme as the same
/// three-part pill with Device in the middle, the note under it while Device is picked, the focus after a refused
/// pick, and the look, accent, text size and notification rows. The client has no component tests, so the markup is
/// read as text.
/// </summary>
public sealed class SettingsPageMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Page => File.ReadAllText(Path.Combine(Client, "Pages", "SettingsPage.razor"));

    private static int Count(string text, string value) => text.Split(value, StringSplitOptions.None).Length - 1;

    [Fact]
    public void LanguageAndTheme_AreTheSamePill_WithDeviceInTheMiddle()
    {
        var page = Page;

        // Theme, look, text size, navigation and language.
        Assert.Equal(5, Count(page, "class=\"lang-switch\""));
        Assert.Contains("<label class=\"lang-option\">", page, StringComparison.Ordinal);
        Assert.Contains("<input type=\"radio\"", page, StringComparison.Ordinal);

        var language = page.IndexOf("BrowserLanguage.Dutch", StringComparison.Ordinal);
        var device = page.IndexOf("Text[\"DeviceOption\"]", language, StringComparison.Ordinal);
        var english = page.IndexOf("BrowserLanguage.English", device, StringComparison.Ordinal);
        Assert.True(language > 0 && device > language && english > device, "The language pill is Nederlands, Device, English.");

        var light = page.IndexOf("BrowserTheme.Light", StringComparison.Ordinal);
        var themeDevice = page.IndexOf("Text[\"DeviceOption\"]", light, StringComparison.Ordinal);
        var dark = page.IndexOf("BrowserTheme.Dark", themeDevice, StringComparison.Ordinal);
        Assert.True(light > 0 && themeDevice > light && dark > themeDevice, "The theme pill is Light, Device, Dark.");

        Assert.True(Count(page, "<LanguageFlag Code=\"@lang\" />") == 1, "One flag in the shared part, for the parts that name a language.");
        Assert.Contains("BrowserLanguage.Dutch, PickLanguage)", page, StringComparison.Ordinal);
        Assert.Contains("BrowserLanguage.English, PickLanguage)", page, StringComparison.Ordinal);
        Assert.Contains("Text[\"ThemeLight\"], null, PickTheme)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void NowNote_ShowsOnlyWhileDeviceIsPicked_AndTheWordIsDevice()
    {
        var page = Page;

        var languageIf = page.IndexOf("@if (_language == BrowserLanguage.SameAsDevice)", StringComparison.Ordinal);
        var languageNow = page.IndexOf("@NowLanguage()", StringComparison.Ordinal);
        var themeIf = page.IndexOf("@if (_theme == BrowserTheme.SameAsDevice)", StringComparison.Ordinal);
        var themeNow = page.IndexOf("@NowTheme()", StringComparison.Ordinal);
        Assert.True(languageIf > 0 && languageNow > languageIf && themeIf > 0 && themeNow > themeIf);

        Assert.Equal("Device", ResourceTexts.Read("Strings.resx")["DeviceOption"]);
        Assert.Equal("Apparaat", ResourceTexts.Read("Strings.nl.resx")["DeviceOption"]);
        foreach (var file in new[] { "Strings.resx", "Strings.nl.resx" })
        {
            var resx = File.ReadAllText(Path.Combine(Client, "Resources", file));
            Assert.DoesNotContain("name=\"LanguageSameAsDevice\"", resx, StringComparison.Ordinal);
            Assert.DoesNotContain("name=\"ThemeSameAsDevice\"", resx, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RefusedPick_KeepsItsFocusPath_AndTheRowsFollowThePillOrder()
    {
        var page = Page;

        Assert.Contains("@key=\"_languageVersion\"", page, StringComparison.Ordinal);
        Assert.Contains("_languageRows[Array.IndexOf(LanguageChoices, _language)].FocusAsync()", page, StringComparison.Ordinal);
        Assert.Contains("[BrowserLanguage.Dutch, BrowserLanguage.SameAsDevice, BrowserLanguage.English]", page, StringComparison.Ordinal);
        Assert.Contains("_languageError = Text[\"LanguageNotSaved\"]", page, StringComparison.Ordinal);
        Assert.Contains("Navigation.NavigateTo(Navigation.Uri, forceLoad: true)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void Accents_AreTheSameListsAsInTheScript()
    {
        var script = File.ReadAllText(Path.Combine(Client, "wwwroot", "js", "app.js"));
        var service = File.ReadAllText(Path.Combine(Client, "Services", "BrowserTheme.cs"));

        foreach (var (look, field) in new[] { ("calm", "CalmAccents"), ("ink", "InkAccents") })
        {
            var inScript = Regex.Match(script, $@"\b{look}: \[(?<list>'[^\]]*')\]").Groups["list"].Value;
            var inService = Regex.Match(service, $@"{field} = \[(?<list>[^\]]*)\]").Groups["list"].Value;

            Assert.NotEmpty(inScript);
            Assert.Equal(inScript, inService.Replace('"', '\''));
        }
    }

    [Theory]
    [InlineData("ReminderSettings.razor")]
    [InlineData("InviteSettings.razor")]
    public void Notifications_AreNamedSwitches(string file)
    {
        var component = File.ReadAllText(Path.Combine(Client, "Components", file));

        Assert.Contains("<input type=\"checkbox\" role=\"switch\" aria-labelledby=", component, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=", component, StringComparison.Ordinal);
    }
}
