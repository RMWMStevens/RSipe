using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace RSipe.Client.Services;

/// <summary>
/// The recipes with unsent work, in localStorage: a write is done when it returns, so typed text survives a reload or a
/// closed app. Each change reads first and writes after, so two tabs don't drop each other's recipes. One per app.
/// </summary>
/// <remarks>
/// Forgotten at sign-out (<c>AccountStore.SignedOutAsync</c>). A session that ends by itself sets them aside instead.
/// </remarks>
public sealed class DeviceRecipeStore(BrowserStorage storage, ILogger<DeviceRecipeStore> logger)
{
    public const string Key = "rsipe.drafts";

    /// <summary>Where a text that can't be read is set aside.</summary>
    public const string UnreadableKey = "rsipe.drafts.unreadable";

    /// <summary>The unsent recipes of a member whose session ended by itself.</summary>
    public const string AsideKey = "rsipe.drafts.aside";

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
        storage.Set(AsideKey, "");
        _raw = storage.Get(Key);
        Changed?.Invoke();
    }

    /// <summary>
    /// The session ended by itself: the recipes of <paramref name="owner"/> leave the list, so nothing shows or sends them,
    /// until <see cref="TakeBack"/>. When the browser refuses the write, they are dropped.
    /// </summary>
    public void SetAside(int owner)
    {
        var data = Read();
        if (data.Items.Count == 0)
            return;

        // Another tab may have set recipes aside already.
        var aside = Aside() is { } older && older.Owner == owner ? older : new DeviceRecipes();
        aside.Owner = owner;
        aside.Items.RemoveAll(recipe => data.Items.Any(other => other.Id == recipe.Id));
        aside.Items.AddRange(data.Items);
        var json = Json(aside);
        // Cleared first, so a full storage has room for the set-aside copy. The counter stays, so no negative id is used twice.
        Update(current => current.Items.Clear());
        storage.Set(AsideKey, json);
        if (storage.Get(AsideKey) != json)
        {
            ClientErrorLogger.ReportHandled("Setting the unsent recipes aside failed: the browser refused the write.", null);
        }
    }

    /// <summary>The member signed in: their set-aside recipes come back, another member's are dropped.</summary>
    public void TakeBack(int member)
    {
        var raw = storage.Get(AsideKey);
        var aside = Aside();
        // Cleared first, so a full storage has room for them.
        storage.Set(AsideKey, "");
        if (aside is null || aside.Owner != member)
            return;

        Update(data => data.Items.AddRange(aside.Items.Where(recipe => data.Items.All(other => other.Id != recipe.Id))));
        // A write the browser refused: they stay aside for the next try.
        if (!IsKept)
        {
            storage.Set(AsideKey, raw!);
        }
    }

    private DeviceRecipes? Aside()
    {
        var raw = storage.Get(AsideKey);
        return string.IsNullOrEmpty(raw) ? null : Parse(raw);
    }

    private static string Json(DeviceRecipes data) => JsonSerializer.Serialize(data, DeviceJsonContext.Default.DeviceRecipes);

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
        var json = Json(data);
        storage.Set(Key, json);
        // A refused write leaves the old value: the cache then stays what Read returns.
        _raw = storage.Get(Key);
        IsKept = _raw == json;
        Changed?.Invoke();
    }
}
