using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The editor's calls that answer late: a publish or photo send started for one recipe must not land on another
/// recipe's draft when the member opens that one during the call (docs/features/recipe-editor.md). The client has no
/// component tests, so the guards are read from the source of <c>EditorPage</c>.
/// </summary>
public sealed class EditorLateAnswerTests
{
    private static readonly string Page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "Editor", "EditorPage.cs"));

    [Fact]
    public void PublishAsync_AnotherRecipeOpened_DoesNotTakeThePublishedRecipesIdAndVersion() =>
        AssertGuarded("protected async Task<bool> PublishAsync()", "Editor.Saved(");

    [Fact]
    public void SendPhotoAsync_AnotherRecipeOpened_DoesNotTouchTheOtherRecipesSlot() =>
        AssertGuarded("private async Task<string?> SendPhotoAsync(", "slot.Done(");

    [Fact]
    public void TakeBoxPhotoFromProductAsync_AnotherRecipeOpened_DoesNotTouchTheOtherRecipesBoxSlot() =>
        AssertGuarded("private async Task<bool> TakeBoxPhotoFromProductAsync(", "Editor.Box.Done(");

    [Fact]
    public void PhotoMessageForAsync_AnotherRecipeOpened_DoesNotFailTheOtherRecipesSlot() =>
        AssertGuarded("private async Task<string> PhotoMessageForAsync(", "slot.Failed(");

    // Each answer is applied only behind a check that the editor still holds the recipe the call was started for:
    // between the await and the mutation there is an Editor.Holds(id) guard.
    private static void AssertGuarded(string signature, string mutation)
    {
        var body = BodyOf(signature);
        var searched = 0;
        var applications = 0;
        while (true)
        {
            var at = body.IndexOf(mutation, searched, StringComparison.Ordinal);
            if (at < 0)
                break;

            applications++;
            var awaitAt = body.LastIndexOf("await ", at, StringComparison.Ordinal);
            var segment = awaitAt < 0 ? body[..at] : body[awaitAt..at];
            Assert.Contains("Editor.Holds(", segment, StringComparison.Ordinal);
            searched = at + mutation.Length;
        }

        Assert.True(applications > 0, $"{signature} holds no {mutation} to guard, so the test checks nothing.");
    }

    // The body of a member: from its signature to the next member at the same indent.
    private static string BodyOf(string signature)
    {
        var start = Page.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"The member is not found: {signature}");
        var rest = Page[(start + signature.Length)..];
        var ends = new[] { "\n    private ", "\n    protected ", "\n    public " }
            .Select(marker => rest.IndexOf(marker, StringComparison.Ordinal))
            .Where(at => at >= 0);
        var end = ends.Min();
        return rest[..end];
    }
}
