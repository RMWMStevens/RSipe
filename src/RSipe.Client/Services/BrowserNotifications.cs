using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>The app's notifications on this device (js/app.js). One that stayed after a session ended shows names to whoever picks the device up.</summary>
public partial class BrowserNotifications
{
    // Virtual only so a test can replace the browser.
    public virtual void CloseAll() => CloseNotifications();

    [JSImport("globalThis.rsipe.closeNotifications")]
    private static partial void CloseNotifications();
}
