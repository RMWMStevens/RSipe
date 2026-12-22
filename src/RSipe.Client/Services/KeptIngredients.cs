using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RSipe.Lib;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The ingredient list and the grams per cup kept on this device, for the pages that need them without a connection.
/// One per app.
/// </summary>
/// <remarks>Forgotten at the end of a session (<c>AccountStore.SignedOutAsync</c>): the list holds the member's own ingredients.</remarks>
public sealed class KeptIngredients(BrowserStorage storage, TimeProvider? time = null)
{
    public const string IngredientsKey = "rsipe.ingredients";
    public const string GramsKey = "rsipe.grams-per-cup";
    private const string FetchedKey = "rsipe.ingredients-at";

    /// <summary>After this long the lists are fetched again in the background.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(1);

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public IngredientName[]? Ingredients => Read(IngredientsKey, RSipeJsonContext.Default.IngredientNameArray);

    public GramsPerCup[]? Grams => Read(GramsKey, RSipeJsonContext.Default.GramsPerCupArray);

    /// <summary>True when the background fetch is due.</summary>
    public bool IsOld =>
        !long.TryParse(storage.Get(FetchedKey), NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
        || _time.GetUtcNow().UtcTicks - ticks > MaxAge.Ticks;

    public void Keep(IngredientName[] ingredients)
    {
        storage.Set(IngredientsKey, JsonSerializer.Serialize(ingredients, RSipeJsonContext.Default.IngredientNameArray));
        storage.Set(FetchedKey, _time.GetUtcNow().UtcTicks.ToString(CultureInfo.InvariantCulture));
    }

    public void Keep(GramsPerCup[] grams) => storage.Set(GramsKey, JsonSerializer.Serialize(grams, RSipeJsonContext.Default.GramsPerCupArray));

    public void Clear()
    {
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

    private T? Read<T>(string key, JsonTypeInfo<T> type) where T : class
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
