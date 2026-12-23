using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>Counts the times the app closed its notifications.</summary>
internal sealed class FakeNotifications : BrowserNotifications
{
    public int Closed { get; private set; }

    public override void CloseAll() => Closed++;
}
