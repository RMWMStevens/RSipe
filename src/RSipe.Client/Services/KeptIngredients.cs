using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The ingredient list and the grams per cup kept on this device, for the pages that need them without a connection. The
/// ingredient list is also kept in memory, so the next screen that needs it asks no server. One per app.
/// </summary>
/// <remarks>Forgotten at the end of a session (<c>AccountStore.SignedOutAsync</c>): the list holds the member's own ingredients.</remarks>
public sealed class KeptIngredients(BrowserStorage storage, TimeProvider? time = null)
{
    public const string IngredientsKey = "rsipe.ingredients";
    public const string GramsKey = "rsipe.grams-per-cup";
    private const string FetchedKey = "rsipe.ingredients-at";

    /// <summary>After this long the lists are fetched again in the background.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(1);

    /// <summary>After this long the list in memory is asked again, for what another member or a deploy put in it.</summary>
    public static readonly TimeSpan MemoryAge = TimeSpan.FromHours(1);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private IngredientName[]? _inMemory;
    private DateTimeOffset _inMemorySince;

    /// <summary>
    /// Counts the drops and clears. An answer to a call that started at another number may lack a change, so
    /// <see cref="RecipeApi.IngredientsAsync"/> does not keep it.
    /// </summary>
    public int Generation { get; private set; }

    /// <summary>The list in memory, or <see langword="null"/> when there is none or it is <see cref="MemoryAge"/> old.</summary>
    public IngredientName[]? InMemory => _time.GetUtcNow() - _inMemorySince < MemoryAge ? _inMemory : null;

    public IngredientName[]? Ingredients => Read(storage, IngredientsKey, RSipeJsonContext.Default.IngredientNameArray);

    public GramsPerCup[]? Grams => Read(storage, GramsKey, RSipeJsonContext.Default.GramsPerCupArray);

    /// <summary>
    /// True when the background fetch is due: the list is <see cref="MaxAge"/> old, or no grams per cup are kept, which a
    /// failed call of their own would else leave missing for that long.
    /// </summary>
    public bool IsOld =>
        !long.TryParse(storage.Get(FetchedKey), NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
        || _time.GetUtcNow().UtcTicks - ticks > MaxAge.Ticks
        || string.IsNullOrEmpty(storage.Get(GramsKey));

    public void Keep(IngredientName[] ingredients)
    {
        (_inMemory, _inMemorySince) = (ingredients, _time.GetUtcNow());
        storage.Set(IngredientsKey, JsonSerializer.Serialize(ingredients, RSipeJsonContext.Default.IngredientNameArray));
        storage.Set(FetchedKey, _time.GetUtcNow().UtcTicks.ToString(CultureInfo.InvariantCulture));
    }

    public void Keep(GramsPerCup[] grams) => storage.Set(GramsKey, JsonSerializer.Serialize(grams, RSipeJsonContext.Default.GramsPerCupArray));

    /// <summary>Forgets the list in memory. The device's copy stays, for use without a connection.</summary>
    private void Drop()
    {
        Generation++;
        _inMemory = null;
    }

    /// <summary>
    /// The answer of a call that can change which ingredients the member sees, or their names, or that names ingredients of the
    /// list. The list in memory goes when the call is done, also when it failed: the server may have applied it.
    /// </summary>
    public async Task<T> DropAfterAsync<T>(Task<T> call)
    {
        try
        {
            return await call;
        }
        finally
        {
            Drop();
        }
    }

    public void Clear()
    {
        Drop();
        storage.Set(IngredientsKey, "");
        storage.Set(GramsKey, "");
        storage.Set(FetchedKey, "");
    }

    /// <summary>
    /// The list <paramref name="call"/> gets from the API, which <paramref name="keep"/> then keeps. Without a connection, or
    /// with no answer, it is the kept one that <paramref name="read"/> gives (<see cref="ApiResult{T}.FromCopy"/>).
    /// </summary>
    public static async Task<ApiResult<T>> ThroughAsync<T>(ApiStatus status, Func<Task<ApiResult<T>>> call, Func<T?> read, Action<T> keep)
        where T : class
    {
        if (status.IsUnreachable && read() is { } atOnce)
            return new(ApiOutcome.Ok, atOnce, [], FromCopy: true);

        var result = await call();
        if (result.IsOk)
        {
            keep(result.Value!);
        }
        else if (result.Outcome is ApiOutcome.Failed or ApiOutcome.Unavailable && read() is { } held)
        {
            return new(ApiOutcome.Ok, held, [], FromCopy: true);
        }

        return result;
    }

    // One read of a kept JSON value, shared with the other kept copies: null when the key is empty or the text does not read.
    internal static T? Read<T>(BrowserStorage storage, string key, JsonTypeInfo<T> type) where T : class
    {
        var raw = storage.Get(key);
        if (string.IsNullOrEmpty(raw))
            return null;

        try
        {
            return JsonSerializer.Deserialize(raw, type);
        }
        catch (JsonException)
        {
            // An older or broken list: the next fetch replaces it.
            return null;
        }
    }
}
