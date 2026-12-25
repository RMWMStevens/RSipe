namespace RSipe.Client.Services;

/// <summary>
/// The switch "Group by store" of the shopping list, kept on this device in <c>localStorage</c> and off until the member turns
/// it on. It only changes the text of Share and Copy. A sign-out does not clear it. One per app.
/// </summary>
public sealed class GroupByStoreChoice(BrowserStorage storage)
{
    /// <summary>The key of the switch in <c>localStorage</c>.</summary>
    private const string StorageKey = "rsipe.shopping.by-store";

    private const string On = "on";

    private bool? _grouped;

    public bool Grouped
    {
        get => _grouped ??= storage.Get(StorageKey) == On;
        set
        {
            _grouped = value;
            storage.Set(StorageKey, value ? On : "off");
        }
    }
}
