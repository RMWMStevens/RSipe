using System.Text.Json;
using RSipe.Lib.Push;

namespace RSipe.App.Tests.Support;

/// <summary>A push that a test sent: where to, the title and body of the notification, and the whole payload as JSON.</summary>
public sealed record SentPush(PushTarget Target, string Title, string Body, TimeSpan TimeToLive, string Json = "");

/// <summary>Keeps the pushes instead of sending them, so no test reaches a real push service.</summary>
public sealed class FakePushSender : IPushSender
{
    private int _keys;

    public LockedList<SentPush> Sent { get; } = [];

    /// <summary>What every send answers with.</summary>
    public PushOutcome Outcome { get; set; } = PushOutcome.Sent;

    public VapidKeys NewKeys()
    {
        var number = Interlocked.Increment(ref _keys);
        return new VapidKeys($"public-{number}", $"private-{number}");
    }

    /// <summary>A send to this address throws, as a bug in one device's send would.</summary>
    public string? ThrowsFor { get; set; }

    /// <summary>When set, every send waits until the test completes it, as a slow push service would.</summary>
    public TaskCompletionSource? Hold { get; set; }

    public async Task<PushOutcome> SendAsync(PushTarget target, VapidKeys keys, byte[] payload, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        if (Hold is { } hold)
        {
            await hold.Task.WaitAsync(cancellationToken);
        }

        if (target.Endpoint == ThrowsFor)
        {
            throw new InvalidOperationException("Synthetic test failure");
        }

        using var message = JsonDocument.Parse(payload);
        Sent.Add(new SentPush(
            target, message.RootElement.GetProperty("title").GetString()!, message.RootElement.GetProperty("body").GetString()!, timeToLive,
            System.Text.Encoding.UTF8.GetString(payload)));
        return Outcome;
    }
}
