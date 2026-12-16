using System.Text.Json;
using RSipe.Lib.Push;

namespace RSipe.App.Tests.Support;

/// <summary>A push that a test sent: where to, and the title and body of the notification.</summary>
public sealed record SentPush(PushTarget Target, string Title, string Body, TimeSpan TimeToLive);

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

    public Task<PushOutcome> SendAsync(PushTarget target, VapidKeys keys, byte[] payload, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        if (target.Endpoint == ThrowsFor)
        {
            throw new InvalidOperationException("Synthetic test failure");
        }

        using var message = JsonDocument.Parse(payload);
        Sent.Add(new SentPush(
            target, message.RootElement.GetProperty("title").GetString()!, message.RootElement.GetProperty("body").GetString()!, timeToLive));
        return Task.FromResult(Outcome);
    }
}
