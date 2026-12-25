using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

// The client's parts of the requests to join that have no logic of their own to test: where they show, and for whom.
public sealed class JoinRequestMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    [Fact]
    public void SignInForm_HasAButtonToTheForm()
    {
        Assert.Contains("<a class=\"button button-outline\" href=\"/#join\">@Text[\"AskToJoin\"]</a>", Read("Components/SignInForm.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void People_ShowsWhomTheVisitorKnows_OnlyWhenTheRequestHasIt()
    {
        var people = Read("Pages/People.razor");

        Assert.Contains("@if (request.Knows is { } knows)", people, StringComparison.Ordinal);
        Assert.Contains("@Text[\"KnowsName\", knows]", people, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_ShowsTheSwitchToTheAdminOnly()
    {
        var settings = Read("Pages/SettingsPage.razor").ReplaceLineEndings("\n");

        var admin = settings.IndexOf("@if (Account.IsAdmin)", StringComparison.Ordinal);
        var component = settings.IndexOf("<InviteSettings JoinRequests=\"true\" />", StringComparison.Ordinal);
        // Only the Admin card opens between the if and the switch: nothing closes the if first.
        var between = admin >= 0 && component > admin ? settings[(admin + "@if (Account.IsAdmin)".Length)..component] : null;
        Assert.True(between is not null && between.TrimStart().StartsWith('{') && !between.Contains('}'), "The switch is inside the admin's if.");
    }

    [Fact]
    public void BadgeAndRow_ShowTheWaitingRequests()
    {
        var button = Read("Layout/AccountButton.razor");

        Assert.Contains("Invitations.Count + Account.JoinRequests", button, StringComparison.Ordinal);
        Assert.Contains("AccountText.JoinRequests(Text,", button, StringComparison.Ordinal);
        Assert.Contains("AccountText.JoinRequests(Text, Account.JoinRequests)", Read("Pages/AccountPage.razor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Form_HidesAMessageThatIsNotThere()
    {
        var css = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.App", "wwwroot", "css", "landing.css")).ReplaceLineEndings("\n");

        // The message's own "display: flex" beats the browser's rule for "hidden", so it needs a stronger one.
        Assert.Contains(".join .error[hidden] {\n    display: none;\n}", css, StringComparison.Ordinal);
    }

    [Fact]
    public void InstalledApp_ShowsTheFormOnlyForItsLink()
    {
        var css = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.App", "wwwroot", "css", "landing.css"));

        // Without #join the page moves on to /app/, and the form must not flash meanwhile.
        Assert.Contains("[data-platform=\"installed\"] :is(.hero-pictures, .more, .reasons, .features, .can, .join:not(:target), footer)", css, StringComparison.Ordinal);
    }

    private static string Read(string file) => File.ReadAllText(Path.Combine(Client, file));
}
