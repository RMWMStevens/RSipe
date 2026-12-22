using System.Text.Json;

namespace RSipe.Client.Services;

/// <summary>
/// The dish photos that wait for their recipe to reach the server, or for a connection. The list is in localStorage, the
/// bytes in the browser (<see cref="IPhotoFiles"/>), so a start with none kept loads no script and opens no database. One
/// per app; <see cref="Outbox"/> sends them.
/// </summary>
/// <remarks>
/// Forgotten at sign-out (<c>AccountStore.SignedOutAsync</c>). A session that ends by itself keeps them: each names its member,
/// and only that member sees or sends it.
/// </remarks>
public sealed class PendingPhotoStore(BrowserStorage storage, IPhotoFiles files)
{
    public const string Key = "rsipe.photos";

    // The restored photos of this app session, by key: one preview address each.
    private readonly Dictionary<string, (string Handle, string PreviewUrl)> _open = [];

    private string? _raw;
    private List<PendingPhoto> _items = [];

    /// <summary>Raised after a change, so the screens follow.</summary>
    public event Action? Changed;

    public IReadOnlyList<PendingPhoto> All => Read();

    /// <summary>The photo of this member that waits for the recipe, or <see langword="null"/>.</summary>
    public PendingPhoto? Find(int recipeId, int? member) => Read().Find(photo => photo.RecipeId == recipeId && photo.Member == (member ?? 0));

    /// <summary>How many recipes have something that waits: those in <paramref name="recipes"/>, and those with a kept photo of the member.</summary>
    public int CountWith(IEnumerable<int> recipes, int? member) =>
        recipes.Union(Read().Where(photo => photo.Member == (member ?? 0)).Select(photo => photo.RecipeId)).Count();

    /// <summary>
    /// Keeps the picked photo for the recipe, in place of an older one. False when the browser refuses: the photo then
    /// stays in the editor only.
    /// </summary>
    public async Task<bool> KeepAsync(int recipeId, int? member, string handle, int width, int height)
    {
        var photo = new PendingPhoto { Key = Guid.NewGuid().ToString("N"), RecipeId = recipeId, Member = member ?? 0, Width = width, Height = height };
        if (!await files.KeepAsync(handle, photo.Key))
            return false;

        await RemoveAsync(recipeId);
        var items = Read();
        items.Add(photo);
        if (Write(items))
            return true;

        items.Remove(photo);
        await files.DiscardAsync(photo.Key);
        return false;
    }

    /// <summary>As <see cref="OpenAsync"/>, to show it: a read that fails gives no preview now, and keeps the photo.</summary>
    public async Task<(string Handle, string PreviewUrl)?> PreviewAsync(PendingPhoto photo)
    {
        try
        {
            return await OpenAsync(photo);
        }
        catch (Exception exception)
        {
            ClientErrorLogger.ReportHandled($"Showing a kept photo failed: {exception.Message}", exception.ToString());
            return null;
        }
    }

    /// <summary>
    /// The kept photo, ready to show and to send, or <see langword="null"/> when its bytes are gone. Throws when the browser
    /// can't read them.
    /// </summary>
    public async Task<(string Handle, string PreviewUrl)?> OpenAsync(PendingPhoto photo)
    {
        if (_open.TryGetValue(photo.Key, out var open))
            return open;

        if (await files.RestoreAsync(photo.Key) is not { } restored)
            return null;

        // Another caller restored it meanwhile: theirs stands.
        if (_open.TryGetValue(photo.Key, out open))
        {
            files.Release(restored.Handle);
            return open;
        }

        _open[photo.Key] = restored;
        return restored;
    }

    /// <summary>Drops the photos that wait for the recipe.</summary>
    public Task RemoveAsync(int recipeId) => RemoveAsync(photo => photo.RecipeId == recipeId);

    /// <summary>Drops one kept photo, such as after it was sent: a newer pick for the same recipe stays.</summary>
    public Task RemoveKeyAsync(string key) => RemoveAsync(photo => photo.Key == key);

    /// <summary>Another member signed in: the last one's photos go.</summary>
    public Task KeepOnlyAsync(int member) => RemoveAsync(photo => photo.Member != member && photo.Member != 0);

    /// <summary>Drops every kept photo, also bytes the list does not name, such as after a delete that failed.</summary>
    public async Task ClearAsync()
    {
        await RemoveAsync(photo => true);
        await DiscardAsync("");
    }

    /// <summary>The new recipe landed: its photo waits for the server's id.</summary>
    public void Move(int id, int serverId)
    {
        var items = Read();
        var moved = false;
        foreach (var photo in items.Where(photo => photo.RecipeId == id))
        {
            photo.RecipeId = serverId;
            moved = true;
        }

        if (moved)
        {
            Write(items);
        }
    }

    /// <summary>The server did not take the photo: it is not sent again.</summary>
    public void Refuse(string key)
    {
        var items = Read();
        if (items.Find(photo => photo.Key == key) is not { } refused)
            return;

        refused.Refused = true;
        Write(items);
    }

    private async Task RemoveAsync(Predicate<PendingPhoto> match)
    {
        var items = Read();
        var gone = items.FindAll(match);
        if (gone.Count == 0)
            return;

        items.RemoveAll(match);
        Write(items);
        foreach (var photo in gone)
        {
            if (_open.Remove(photo.Key, out var open))
            {
                files.Release(open.Handle);
            }

            await DiscardAsync(photo.Key);
        }
    }

    // A script that does not load must not stop a sign-out: the list names the photo no more, so nothing shows or sends it.
    private async Task DiscardAsync(string key)
    {
        try
        {
            await files.DiscardAsync(key);
        }
        catch (Exception exception)
        {
            ClientErrorLogger.ReportHandled($"Deleting a kept photo failed: {exception.Message}", exception.ToString());
        }
    }

    private List<PendingPhoto> Read()
    {
        var raw = storage.Get(Key);
        if (raw == _raw)
            return _items;

        _raw = raw;
        _items = [];
        if (!string.IsNullOrEmpty(raw))
        {
            try
            {
                _items = JsonSerializer.Deserialize(raw, DeviceJsonContext.Default.ListPendingPhoto) ?? [];
            }
            catch (JsonException exception)
            {
                ClientErrorLogger.ReportHandled($"The list of kept photos can't be read: {exception.Message}", exception.ToString());
            }
        }

        return _items;
    }

    private bool Write(List<PendingPhoto> items)
    {
        var json = items.Count == 0 ? "" : JsonSerializer.Serialize(items, DeviceJsonContext.Default.ListPendingPhoto);
        storage.Set(Key, json);
        _raw = storage.Get(Key);
        var kept = (_raw ?? "") == json;
        // A refused write leaves the old value: the next read parses that again.
        if (!kept)
        {
            _raw = null;
        }

        Changed?.Invoke();
        return kept;
    }
}
