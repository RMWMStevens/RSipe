using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/step-timers.js: the chime, the vibration and the screen wake lock. The module loads on first
/// use with <see cref="JSHost.ImportAsync"/>, so a start without timers loads nothing of it
/// (docs/fast-start.md, rule 7). Calls go through <c>[JSImport]</c>, as <see cref="BrowserStorage"/> does.
/// </summary>
internal static partial class StepTimerScript
{
    private const string Module = "StepTimers";

    private static Task? _import;

    /// <summary>Loads the module, once. A failed load stays failed until the app restarts.</summary>
    public static Task LoadAsync() =>
        // The path is relative to _framework/, where dotnet.js is.
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/step-timers.js")
            : Task.FromException(new PlatformNotSupportedException("The timer script needs a browser."));

    /// <summary>Called once after loading. <paramref name="onVisible"/> runs each time the app comes back to the foreground.</summary>
    [JSImport("init", Module)]
    public static partial void Init([JSMarshalAs<JSType.Function>] Action onVisible);

    /// <summary>Wakes the audio. Call it inside the tap that starts a timer.</summary>
    [JSImport("arm", Module)]
    public static partial void Arm();

    /// <summary>Keeps the screen on, or lets it go.</summary>
    [JSImport("holdScreen", Module)]
    public static partial void HoldScreen(bool wanted);

    /// <summary>Tells the script that cooking mode is open or closed: it keeps the screen on while open, until 30 minutes pass without a touch.</summary>
    [JSImport("cooking", Module)]
    public static partial void Cooking(bool open);

    /// <summary>Chimes and vibrates for a timer that ended at <paramref name="endedAtMilliseconds"/> (Unix time), until <see cref="Silence"/> or 1 minute after the end.</summary>
    [JSImport("ring", Module)]
    public static partial void Ring(string key, double endedAtMilliseconds);

    /// <summary>Scrolls the element with this id to the middle of the window, if there is one.</summary>
    [JSImport("scrollTo", Module)]
    public static partial void ScrollTo(string elementId);

    /// <summary>Stops the ringing of a timer.</summary>
    [JSImport("silence", Module)]
    public static partial void Silence(string key);
}
