using RSipe.Client.Services;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The editor's state of one photo: what the server holds and the change that waits for the recipe's save.
public sealed class PhotoSlotTests
{
    private static readonly PhotoInfo Held = new("held-name-aaaaaaaaaaaa", 1600, 1200, 320, 240);

    private static PhotoSlot Slot(PhotoInfo? current = null)
    {
        var slot = new PhotoSlot(PhotoKind.Dish);
        slot.Reset(current);
        return slot;
    }

    [Fact]
    public void Reset_NoSavedPhoto_HasNoPhotoAndNothingPending()
    {
        var slot = Slot();

        Assert.False(slot.HasPhoto);
        Assert.False(slot.HasPending);
        Assert.Null(slot.PreviewUrl(7));
    }

    [Fact]
    public void Pick_WaitsForTheSave_AndShowsTheLocalPreview()
    {
        var slot = Slot(Held);

        slot.Pick("handle", "blob:preview", 800, 600);

        Assert.True(slot.HasPending);
        Assert.True(slot.HasPhoto);
        Assert.Equal("blob:preview", slot.PreviewUrl(7));
        Assert.Equal((800, 600), slot.PreviewSize);
    }

    [Fact]
    public void Delete_OfASavedPhoto_WaitsForTheSave_AndHidesThePreview()
    {
        var slot = Slot(Held);

        slot.Delete();

        Assert.True(slot.DeletePending);
        Assert.True(slot.HasPending);
        Assert.False(slot.HasPhoto);
        Assert.Null(slot.PreviewUrl(7));
    }

    [Fact]
    public void Delete_WithNoSavedPhoto_OnlyDropsThePick()
    {
        var slot = Slot();
        slot.Pick("handle", "blob:preview", 800, 600);

        slot.Delete();

        Assert.False(slot.HasPending);
        Assert.False(slot.HasPhoto);
        Assert.Null(slot.PickedHandle);
    }

    [Fact]
    public void Pick_AfterADelete_ReplacesTheDeletion()
    {
        var slot = Slot(Held);
        slot.Delete();

        slot.Pick("handle", "blob:preview", 800, 600);

        Assert.False(slot.DeletePending);
        Assert.Equal("handle", slot.PickedHandle);
    }

    [Fact]
    public void PreviewUrl_SavedPhoto_ShowsTheSmallVersionAtItsSize()
    {
        var slot = Slot(Held);

        Assert.Equal($"/api/v1/recipes/7/photos/{Held.Name}/small", slot.PreviewUrl(7));
        Assert.Equal((320, 240), slot.PreviewSize);
        Assert.Null(slot.PreviewUrl(null));
    }

    [Fact]
    public void SetCurrent_KeepsAChangeThatWaits()
    {
        var slot = Slot(Held);
        slot.Delete();

        slot.SetCurrent(Held with { Name = "other-name-aaaaaaaaaaaaa" });

        Assert.True(slot.DeletePending);
        Assert.Equal("other-name-aaaaaaaaaaaaa", slot.Current!.Name);
    }

    [Fact]
    public void Done_TakesTheServersAnswer_AndClearsTheChange()
    {
        var slot = Slot();
        slot.Pick("handle", "blob:preview", 800, 600);

        slot.Done(Held);

        Assert.False(slot.HasPending);
        Assert.Equal(Held, slot.Current);
        Assert.True(slot.HasPhoto);
    }

    [Fact]
    public void Drop_ClearsTheChange_AndKeepsWhatTheServerHolds()
    {
        var slot = Slot(Held);
        slot.Delete();

        slot.Drop();

        Assert.False(slot.HasPending);
        Assert.Equal(Held, slot.Current);
        Assert.True(slot.HasPhoto);
    }

    [Fact]
    public void Failed_Invalid_DropsThePick_SoNoRetrySendsItAgain()
    {
        var slot = Slot();
        slot.Pick("handle", "blob:preview", 800, 600);

        slot.Failed(ApiOutcome.Invalid);

        Assert.False(slot.HasPending);
    }

    [Theory]
    [InlineData(ApiOutcome.TooMany)]
    [InlineData(ApiOutcome.Failed)]
    [InlineData(ApiOutcome.Forbidden)]
    public void Failed_OtherOutcome_KeepsThePick(ApiOutcome outcome)
    {
        var slot = Slot();
        slot.Pick("handle", "blob:preview", 800, 600);

        slot.Failed(outcome);

        Assert.True(slot.HasPending);
        Assert.Equal("handle", slot.PickedHandle);
    }

    [Theory]
    [InlineData(SourceKind.Own, false)]
    [InlineData(SourceKind.Website, false)]
    [InlineData(SourceKind.Product, true)]
    public void DropBoxUnlessProduct_DropsTheBoxPickOnlyForAnotherSource(SourceKind source, bool kept)
    {
        var editor = new RecipeEditor();
        editor.StartNew();
        editor.Draft!.Source = source;
        editor.Box.Pick("handle", "blob:preview", 800, 600);
        editor.Dish.Pick("dish-handle", "blob:dish", 800, 600);

        editor.DropBoxUnlessProduct();

        Assert.Equal(kept, editor.Box.HasPending);
        Assert.True(editor.Dish.HasPending);
    }

    [Fact]
    public void DropBoxUnlessProduct_DuringABoxPick_MakesTheAnswerStale()
    {
        var editor = new RecipeEditor();
        editor.StartNew();
        editor.Draft!.Source = SourceKind.Own;
        var generation = editor.Box.BeginPick();

        editor.DropBoxUnlessProduct();

        Assert.False(editor.Box.IsCurrent(generation));
        Assert.False(editor.Box.Preparing);
    }

    [Fact]
    public void Pick_AnOlderGeneration_IsNoLongerCurrent()
    {
        var slot = Slot();
        slot.Pick("old-handle", "blob:old", 800, 600);
        var generation = slot.BeginPick();
        slot.EndPick();

        slot.Pick("new-handle", "blob:new", 800, 600);

        Assert.False(slot.IsCurrent(generation));
        Assert.Equal("new-handle", slot.PickedHandle);
    }

    [Fact]
    public void Reset_StartsWithWhatTheServerHolds_AndDropsAPick()
    {
        var slot = Slot();
        slot.Pick("handle", "blob:preview", 800, 600);

        slot.Reset(Held);

        Assert.False(slot.HasPending);
        Assert.Equal(Held, slot.Current);
    }

    [Fact]
    public void BeginPick_WithNoWait_StartsTheWaitAndRaisesChanged()
    {
        var slot = Slot();
        var raised = 0;
        slot.Changed += () => raised++;

        var generation = slot.BeginPick();

        Assert.True(slot.Preparing);
        Assert.True(slot.IsCurrent(generation));
        Assert.Equal(1, raised);
    }

    [Fact]
    public void EndPick_DuringAWait_EndsItAndKeepsTheAnswerApplicable()
    {
        var slot = Slot();
        var generation = slot.BeginPick();

        slot.EndPick();

        Assert.False(slot.Preparing);
        Assert.True(slot.IsCurrent(generation));
    }

    [Fact]
    public void BeginPick_AnOlderPick_IsNoLongerCurrent()
    {
        var slot = Slot();
        var older = slot.BeginPick();

        var newer = slot.BeginPick();

        Assert.False(slot.IsCurrent(older));
        Assert.True(slot.IsCurrent(newer));
        Assert.True(slot.Preparing);
    }

    [Fact]
    public void CancelPick_DuringAWait_EndsItAndDropsTheAnswer()
    {
        var slot = Slot();
        var generation = slot.BeginPick();
        var raised = 0;
        slot.Changed += () => raised++;

        slot.CancelPick();

        Assert.False(slot.Preparing);
        Assert.False(slot.IsCurrent(generation));
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Reset_DuringAWait_EndsItAndDropsTheAnswer()
    {
        var slot = Slot();
        var generation = slot.BeginPick();

        slot.Reset(Held);

        Assert.False(slot.Preparing);
        Assert.False(slot.IsCurrent(generation));
    }
}
