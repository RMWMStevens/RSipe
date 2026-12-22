using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The open invites on the People page (docs/features/accounts.md). The client has no component tests, so the markup
/// is read as text.
/// </summary>
public sealed class PeopleMarkupTests
{
    private static readonly string Page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "People.razor"));

    [Fact]
    public void Invite_OverItsDays_SaysExpired()
    {
        Assert.Contains("@Text[invite.Expired ? \"Expired\" : \"Waiting\"]", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void SendAgain_LoadsThePeopleAgain()
    {
        var start = Page.IndexOf("private async Task SendAgainAsync", StringComparison.Ordinal);
        var sent = Page.IndexOf("if (result.IsOk)", start, StringComparison.Ordinal);
        var failed = Page.IndexOf("else", sent, StringComparison.Ordinal);

        Assert.Contains("await LoadAsync();", Page[sent..failed], StringComparison.Ordinal);
    }
}
