using System.Text.RegularExpressions;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>A 401 of the share panel ends the session, as on the rest of the recipe page (docs/features/accounts.md).</summary>
public sealed class ShareDialogMarkupTests
{
    [Fact]
    public void EveryShareCall_ChecksForASignedOutAnswer()
    {
        var client = Path.Combine(Repository.Root(), "src", "RSipe.Client");
        var dialog = File.ReadAllText(Path.Combine(client, "Components", "ShareDialog.razor"));
        var page = File.ReadAllText(Path.Combine(client, "Pages", "RecipePage.razor"));

        var calls = Regex.Count(dialog, "await Recipes\\.");

        Assert.Equal(5, calls);
        Assert.Equal(calls, Regex.Count(dialog, "await SignedOutAsync\\(result\\.Outcome\\)"));
        Assert.Contains("OnSessionEnded=\"ShowSignedOut\"", page[page.IndexOf("<ShareDialog", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }
}
