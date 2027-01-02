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
        AssertGuarded("protected async Task<bool> PublishAsync()", "Editor.Saved(", "Editor.Holds(");

    [Fact]
    public void SendPhotoAsync_AnOldAnswer_DoesNotTouchTheCurrentRecipesSlot() =>
        AssertGuarded("private async Task<string?> SendPhotoAsync(", "slot.Done(", "Editor.Holds(id, draft)", "slot.IsCurrent(generation)");

    [Fact]
    public void TakeBoxPhotoFromProductAsync_AnOldAnswer_DoesNotTouchTheCurrentRecipesBoxSlot() =>
        AssertGuarded("private async Task<bool> TakeBoxPhotoFromProductAsync(", "Editor.Box.Done(", "Editor.Holds(id, draft)", "Editor.Box.IsCurrent(generation)");

    [Fact]
    public void PhotoMessageForAsync_AnOldAnswer_DoesNotFailTheCurrentRecipesSlot() =>
        AssertGuarded("private async Task<string> PhotoMessageForAsync(", "slot.Failed(", "Editor.Holds(id, draft)", "slot.IsCurrent(generation)");

    [Fact]
    public void ApplyPhotosAsync_AnOldSend_StopsBeforeAMessageOrTheNextSend()
    {
        var body = BodyOf("private async Task<bool> ApplyPhotosAsync()");
        var send = body.IndexOf("await SendPhotoAsync", StringComparison.Ordinal);
        var message = body.IndexOf("PhotoMessage = message", send, StringComparison.Ordinal);
        var segment = body[send..message];

        Assert.Contains("Editor.Holds(id, draft)", segment, StringComparison.Ordinal);
        Assert.Contains("slot.IsCurrent(generation)", segment, StringComparison.Ordinal);
    }

    [Fact]
    public void KeepDishPhotoAsync_AnOldKeep_StopsBeforeDroppingTheCurrentPick()
    {
        var body = BodyOf("private async Task<bool> KeepDishPhotoAsync(");
        var keep = body.IndexOf("await Photos.KeepAsync", StringComparison.Ordinal);
        var drop = body.IndexOf("slot.Drop()", keep, StringComparison.Ordinal);
        var segment = body[keep..drop];

        Assert.Contains("Editor.Holds(id, draft)", segment, StringComparison.Ordinal);
        Assert.Contains("slot.IsCurrent(generation)", segment, StringComparison.Ordinal);
    }

    [Fact]
    public void SaveAsync_AnOldKeep_StopsBeforeRemovingAPhotoOrSendingTheRecipe()
    {
        var body = BodyOf("protected async Task<bool> SaveAsync(");
        var keep = body.IndexOf("await KeepDishPhotoAsync", StringComparison.Ordinal);
        var send = body.IndexOf("await Outbox.SendAsync", keep, StringComparison.Ordinal);
        var segment = body[keep..send];

        Assert.Contains("Editor.HoldsDraft(draft)", segment, StringComparison.Ordinal);
        Assert.Contains("Editor.Dish.IsCurrent(photoGeneration)", segment, StringComparison.Ordinal);
    }

    // Each answer is applied only behind the guards for the draft and slot generation the call started with.
    private static void AssertGuarded(string signature, string mutation, params string[] guards)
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
            foreach (var guard in guards)
            {
                Assert.Contains(guard, segment, StringComparison.Ordinal);
            }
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
