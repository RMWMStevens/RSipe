using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace RSipe.Client.Services;

/// <summary>
/// The recipes with unsent work, in localStorage: a write is done when it returns, so typed text survives a reload or a
/// closed app. Each change reads first and writes after, so two tabs don't drop each other's recipes. One per app.
/// </summary>
/// <remarks>Forgotten at the end of a session (<c>AccountStore.SignedOutAsync</c>).</remarks>
public sealed class DeviceRecipeStore(BrowserStorage storage, ILogger<DeviceRecipeStore> logger)
{
    public const string Key = "rsipe.drafts";

    /// <summary>Where a text that can't be read is set aside.</summary>
    public const string UnreadableKey = "rsipe.drafts.unreadable";

    private string? _raw;
    private DeviceRecipes _data = new();

    /// <summary>Raised after a change, so the screens follow.</summary>
    public event Action? Changed;

    /// <summary>False after a write the browser refused: the work then lives only as long as the app.</summary>
    public bool IsKept { get; private set; } = true;

    public IReadOnlyList<DeviceRecipe> All => Read().Items;

    public DeviceRecipe? Find(int id) => Read().Items.Find(recipe => recipe.Id == id);

    /// <summary>The server's id of a new recipe that had the negative id <paramref name="id"/>, or <see langword="null"/>.</summary>
    public int? SentAs(int id) => Read().Sent.TryGetValue(id, out var sent) ? sent : null;

    /// <summary>A negative id no recipe on this device had.</summary>
    public int NextId()
    {
        var id = 0;
        Update(data => id = --data.LastId);
        return id;
    }

    /// <summary>Keeps <paramref name="recipe"/>, in the place of the one with its id.</summary>
    public void Put(DeviceRecipe recipe) => Update(data =>
    {
        var index = data.Items.FindIndex(other => other.Id == recipe.Id);
        if (index < 0)
        {
            data.Items.Add(recipe);
        }
        else
        {
            data.Items[index] = recipe;
        }
    });

    public void Remove(int id)
    {
        if (Find(id) is null)
            return;

        Update(data => data.Items.RemoveAll(recipe => recipe.Id == id));
    }

    /// <summary>A new recipe landed: it goes on under the server's id, and the old id still leads to it.</summary>
    public void MarkSent(int id, int serverId) => Update(data =>
    {
        data.Sent[id] = serverId;
        if (data.Items.Find(recipe => recipe.Id == id) is { } recipe)
        {
            recipe.Id = serverId;
        }
    });

    public void Clear()
    {
        _data = new DeviceRecipes();
        storage.Set(Key, "");
        storage.Set(UnreadableKey, "");
        _raw = storage.Get(Key);
        Changed?.Invoke();
    }

    private DeviceRecipes Read()
    {
        var raw = storage.Get(Key);
        if (raw == _raw)
            return _data;

        _raw = raw;
        _data = Parse(raw);
        return _data;
    }

    private DeviceRecipes Parse(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return new DeviceRecipes();

        try
        {
            return JsonSerializer.Deserialize(raw, DeviceJsonContext.Default.DeviceRecipes) ?? new DeviceRecipes();
        }
        catch (JsonException exception)
        {
            // Kept aside: the next write would drop it.
            logger.LogError(exception, "The recipes kept on this device can't be read.");
            storage.Set(UnreadableKey, raw);
            return new DeviceRecipes();
        }
    }

    private void Update(Action<DeviceRecipes> change)
    {
        var data = Read();
        change(data);
        var json = JsonSerializer.Serialize(data, DeviceJsonContext.Default.DeviceRecipes);
        storage.Set(Key, json);
        // A refused write leaves the old value: the cache then stays what Read returns.
        _raw = storage.Get(Key);
        IsKept = _raw == json;
        Changed?.Invoke();
    }
}
