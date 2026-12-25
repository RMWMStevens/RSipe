namespace RSipe.Client.Services;

/// <summary>
/// The switch "Ask before quitting" of the Settings page, kept on this device in <c>localStorage</c> and on until the member
/// turns it off. js/app.js reads it at each tap on the start screen of the installed app. A sign-out does not clear it.
/// One per app.
/// </summary>
public sealed class QuitChoice(BrowserStorage storage)
{
    // js/app.js reads this key and "off": change both together.
    private const string StorageKey = "rsipe.quit";

    private const string Off = "off";

    private bool? _asks;

    public bool Asks
    {
        get => _asks ??= storage.Get(StorageKey) != Off;
        set
        {
            _asks = value;
            storage.Set(StorageKey, value ? "on" : Off);
        }
    }
}
