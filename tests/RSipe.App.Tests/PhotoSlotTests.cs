using RSipe.Client.Services;
using RSipe.Lib.Photos;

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
    public void Reset_StartsWithWhatTheServerHolds_AndDropsAPick()
    {
        var slot = Slot();
        slot.Pick("handle", "blob:preview", 800, 600);

        slot.Reset(Held);

        Assert.False(slot.HasPending);
        Assert.Equal(Held, slot.Current);
    }
}
