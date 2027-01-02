using RSipe.Lib.Photos;

namespace RSipe.Client.Services;

/// <summary>
/// One photo of the recipe in the editor, the dish's or the box's: what the server holds, and a change
/// the author made that waits for the recipe's save (<see cref="RecipeEditor"/>). A picked photo's
/// bytes stay in the browser (<see cref="PhotoScript"/>); the slot holds the handle.
/// </summary>
public sealed class PhotoSlot(PhotoKind kind)
{
    public PhotoKind Kind { get; } = kind;

    /// <summary>The photo the server holds, or <see langword="null"/> for none.</summary>
    public PhotoInfo? Current { get; private set; }

    /// <summary>The handle of the picked photo's bytes, or <see langword="null"/> when none is picked.</summary>
    public string? PickedHandle { get; private set; }

    /// <summary>The address of the picked photo's preview, or <see langword="null"/> when none is picked.</summary>
    public string? PickedPreview { get; private set; }

    public int PickedWidth { get; private set; }

    public int PickedHeight { get; private set; }

    /// <summary>A photo that is kept on the device until it can be sent (<see cref="PendingPhotoStore"/>), as its preview.</summary>
    public (string Url, int Width, int Height, bool Refused)? Waiting { get; set; }

    /// <summary>True when the photo the server holds goes at the next save.</summary>
    public bool DeletePending { get; private set; }

    /// <summary>True while a picked photo is being made ready in the browser (<see cref="PhotoScript"/>).</summary>
    public bool Preparing { get; private set; }

    /// <summary>Raised when <see cref="Preparing"/> changes, so the editor's pages can draw again.</summary>
    public event Action? Changed;

    // The pick or change that is wanted now. An older answer is dropped: a newer pick, the stop button, a
    // delete or a reset (the editor closed or loaded another recipe) each raise it.
    private int _generation;

    /// <summary>The generation an asynchronous answer must still have to be applied.</summary>
    public int Generation => _generation;

    /// <summary>Starts the wait for a picked photo. Returns the generation its answer must still have to be applied.</summary>
    public int BeginPick()
    {
        _generation++;
        if (!Preparing)
        {
            Preparing = true;
            Changed?.Invoke();
        }

        return _generation;
    }

    /// <summary>Ends the wait: the answer came, or it failed. The generation stays, so the answer can still be applied.</summary>
    public void EndPick()
    {
        if (Preparing)
        {
            Preparing = false;
            Changed?.Invoke();
        }
    }

    /// <summary>The member stops the wait: the answer, when it comes, is dropped as an older pick's.</summary>
    public void CancelPick()
    {
        _generation++;
        EndPick();
    }

    /// <summary>True when the answer of the pick or change that started with this generation may still be applied.</summary>
    public bool IsCurrent(int generation) => generation == _generation;

    /// <summary>True when the next save has a photo to send or to delete.</summary>
    public bool HasPending => PickedHandle is not null || DeletePending;

    /// <summary>True when the recipe shows a photo of this kind once it is saved.</summary>
    public bool HasPhoto => PickedHandle is not null || (Current is not null && !DeletePending);

    /// <summary>Starts with what the server holds, and drops a change that waits.</summary>
    public void Reset(PhotoInfo? current)
    {
        // A wait that is still running belongs to what was here before: its answer is dropped.
        _generation++;
        EndPick();
        Drop();
        Current = current;
        Waiting = null;
    }

    /// <summary>Takes a photo the author picked, in place of a pick or a deletion that waited.</summary>
    public void Pick(string handle, string previewUrl, int width, int height)
    {
        _generation++;
        Drop();
        PickedHandle = handle;
        PickedPreview = previewUrl;
        PickedWidth = width;
        PickedHeight = height;
    }

    /// <summary>The author takes the photo away: a picked one is dropped, and the one the server holds goes at the next save.</summary>
    public void Delete()
    {
        _generation++;
        Drop();
        DeletePending = Current is not null;
    }

    /// <summary>Takes what the server holds after a save, and keeps a change that still waits.</summary>
    public void SetCurrent(PhotoInfo? current) => Current = current;

    /// <summary>Takes the answer of a send or a deletion: the change is done.</summary>
    public void Done(PhotoInfo? current)
    {
        Drop();
        Current = current;
    }

    /// <summary>
    /// Takes the answer of a send or a deletion that failed. A photo the server refuses
    /// (<see cref="ApiOutcome.Invalid"/>) is dropped, because no retry can help. Any other failure keeps the change.
    /// </summary>
    public void Failed(ApiOutcome outcome)
    {
        if (outcome == ApiOutcome.Invalid)
        {
            Drop();
        }
    }

    /// <summary>Drops the change that waits, and frees a picked photo's bytes.</summary>
    public void Drop()
    {
        if (PickedHandle is not null && OperatingSystem.IsBrowser())
        {
            PhotoScript.Release(PickedHandle);
        }
        PickedHandle = null;
        PickedPreview = null;
        DeletePending = false;
    }

    /// <summary>The address of the photo to show: the picked one, else the small version of the one the server holds, else none.</summary>
    public string? PreviewUrl(int? recipeId) =>
        PickedPreview ?? Waiting?.Url ?? (Current is not null && !DeletePending && recipeId is { } id ? PhotoPaths.Image(id, Current.Name, small: true) : null);

    /// <summary>The size of the photo <see cref="PreviewUrl"/> shows.</summary>
    public (int Width, int Height) PreviewSize =>
        PickedPreview is not null ? (PickedWidth, PickedHeight)
        : Waiting is { } waiting ? (waiting.Width, waiting.Height)
        : (Current?.SmallWidth ?? 0, Current?.SmallHeight ?? 0);
}
