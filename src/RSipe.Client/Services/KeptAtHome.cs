using System.Text.Json;
using RSipe.Lib;
using RSipe.Lib.AtHome;

namespace RSipe.Client.Services;

/// <summary>
/// The At home list kept on this device, for the shopping list without a connection. One per app.
/// </summary>
/// <remarks>Forgotten at the end of a session (<c>AccountStore.SignedOutAsync</c>): the list holds what a member has at home.</remarks>
public sealed class KeptAtHome(BrowserStorage storage)
{
    public const string Key = "rsipe.at-home";

    /// <summary>
    /// Counts the clears. An answer to a call that started at another number may hold a signed-out member's
    /// list, so <see cref="AtHomeApi.ListAsync"/> and the At home page keep it only when the number is unchanged.
    /// </summary>
    public int Generation { get; private set; }

    /// <summary>The kept list, or <see langword="null"/> when there is none or it does not read.</summary>
    public AtHomeList? List => Read();

    public void Keep(AtHomeList list) =>
        storage.Set(Key, JsonSerializer.Serialize(list, RSipeJsonContext.Default.AtHomeList));

    public void Clear()
    {
        Generation++;
        storage.Set(Key, "");
    }

    private AtHomeList? Read()
    {
        var raw = storage.Get(Key);
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(raw, RSipeJsonContext.Default.AtHomeList);
        }
        catch (JsonException)
        {
            // An older or broken list: the next fetch replaces it.
            return null;
        }
    }
}
