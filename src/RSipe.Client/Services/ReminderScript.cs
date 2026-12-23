using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/push.js: this device's freezer reminder and invitation notices. The module loads when the Settings page shows it, with
/// <see cref="JSHost.ImportAsync"/>, so a start loads nothing of it (docs/fast-start.md, rule 7). Calls go through
/// <c>[JSImport]</c>, as <see cref="TypeRowScript"/> does.
/// </summary>
internal static partial class ReminderScript
{
    private const string Module = "Reminder";

    private static Task? _import;

    /// <summary>Loads the module, once. A failed load stays failed until the app restarts.</summary>
    public static Task LoadAsync() =>
        // The path is relative to _framework/, where dotnet.js is.
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/push.js")
            : Task.FromException(new PlatformNotSupportedException("The reminder script needs a browser."));

    /// <summary><c>unsupported</c>, <c>denied</c>, <c>off</c>, <c>on:{minutes}</c> or <c>failed:{minutes}</c>.</summary>
    [JSImport("state", Module)]
    public static partial Task<string> StateAsync();

    /// <summary>Call it from a tap. Returns <c>on</c>, <c>off</c>, <c>denied</c> or <c>failed</c>.</summary>
    [JSImport("turnOn", Module)]
    public static partial Task<string> TurnOnAsync(int minutes);

    /// <summary>Returns <c>on</c> or <c>failed</c>.</summary>
    [JSImport("setTime", Module)]
    public static partial Task<string> SetTimeAsync(int minutes);

    /// <summary>Returns <c>off</c> or <c>failed</c>.</summary>
    [JSImport("turnOff", Module)]
    public static partial Task<string> TurnOffAsync();

    /// <summary>The invitation notices: <c>unsupported</c>, <c>denied</c>, <c>off</c>, <c>on</c> or <c>failed</c>.</summary>
    [JSImport("invitesState", Module)]
    public static partial Task<string> InvitesStateAsync();

    /// <summary>Call it from a tap. Returns <c>on</c>, <c>off</c>, <c>denied</c> or <c>failed</c>.</summary>
    [JSImport("turnInvitesOn", Module)]
    public static partial Task<string> TurnInvitesOnAsync();

    /// <summary>Returns <c>off</c> or <c>failed</c>.</summary>
    [JSImport("turnInvitesOff", Module)]
    public static partial Task<string> TurnInvitesOffAsync();

    /// <summary>The admin's notices about requests to join, with the answers of <see cref="InvitesStateAsync"/>.</summary>
    [JSImport("requestsState", Module)]
    public static partial Task<string> RequestsStateAsync();

    /// <summary>Call it from a tap. Returns <c>on</c>, <c>off</c>, <c>denied</c> or <c>failed</c>.</summary>
    [JSImport("turnRequestsOn", Module)]
    public static partial Task<string> TurnRequestsOnAsync();

    /// <summary>Returns <c>off</c> or <c>failed</c>.</summary>
    [JSImport("turnRequestsOff", Module)]
    public static partial Task<string> TurnRequestsOffAsync();
}
