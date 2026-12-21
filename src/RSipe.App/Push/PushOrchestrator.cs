using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Push;

namespace RSipe.App.Push;

/// <summary>
/// Keeps the server's VAPID keys and each device's push subscription, finds the devices of a member that get a push now,
/// and sends to one device. See docs/features/freezer-reminders.md.
/// </summary>
public sealed class PushOrchestrator(RSipeDbContext database, IPushSender sender, TimeProvider clock, ILogger<PushOrchestrator> logger)
{
    /// <summary>Returns the server's key pair, and makes it at the first need.</summary>
    public async Task<VapidKeys> KeysAsync(CancellationToken cancellationToken)
    {
        if (await ReadKeysAsync(cancellationToken) is { } keys)
        {
            return keys;
        }

        var made = sender.NewKeys();
        database.PushKeys.Add(new PushKey { Id = PushKey.SingleId, PublicKey = made.PublicKey, PrivateKey = made.PrivateKey });
        // Two first calls at the same time: the one that stores its pair first wins, and both answer with it.
        await database.SaveIgnoringConstraintAsync(cancellationToken);
        database.ChangeTracker.Clear();
        logger.LogInformation("Push keys made");
        return (await ReadKeysAsync(cancellationToken))!;
    }

    /// <summary>
    /// Stores the subscription of this session, in place of the one it had. A browser's address that another session
    /// still holds moves to this one. The day of the last check stays, so a change sends no second push that day.
    /// </summary>
    public async Task SaveAsync(int sessionId, PushSubscriptionRequest request, CancellationToken cancellationToken)
    {
        var rows = await database.PushSubscriptions
            .Where(row => row.SessionId == sessionId || row.Endpoint == request.Endpoint)
            .ToListAsync(cancellationToken);
        var kept = rows.Find(row => row.SessionId == sessionId);
        var checkedOn = rows.Max(row => row.CheckedOn);
        database.PushSubscriptions.RemoveRange(rows.Where(row => row != kept));
        if (kept is null)
        {
            kept = new PushSubscription { SessionId = sessionId };
            database.PushSubscriptions.Add(kept);
        }

        kept.Endpoint = request.Endpoint;
        kept.P256dh = request.P256dh;
        kept.Auth = request.Auth;
        kept.Minutes = request.Minutes ?? PushRules.NoReminder;
        kept.Invites = request.Invites;
        kept.Language = request.Language;
        kept.CheckedOn = checkedOn;
        // The app renews the subscription at each start, so two calls of one device can cross: the first one stands.
        await database.SaveIgnoringConstraintAsync(cancellationToken);
    }

    public Task<int> RemoveAsync(int sessionId, CancellationToken cancellationToken) =>
        database.PushSubscriptions.Where(row => row.SessionId == sessionId).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Deletes a subscription that the push service dropped (it answered 404 or 410).</summary>
    public async Task DropAsync(int subscriptionId, CancellationToken cancellationToken)
    {
        await database.PushSubscriptions.Where(row => row.Id == subscriptionId).ExecuteDeleteAsync(cancellationToken);
        logger.LogInformation("Push subscription {SubscriptionId} deleted: the push service dropped it", subscriptionId);
    }

    /// <summary>
    /// The devices of a member that get a push now: a subscription whose session is not past <see cref="Sessions.Lifetime"/>.
    /// <paramref name="invitesOnly"/> keeps only the subscriptions that turned invitation notices on.
    /// </summary>
    public async Task<List<PushSubscription>> DevicesAsync(int userId, bool invitesOnly, CancellationToken cancellationToken)
    {
        var sessionsSince = clock.GetUtcNow().UtcDateTime - Sessions.Lifetime;
        var rows = database.PushSubscriptions.AsNoTracking();
        if (invitesOnly)
        {
            rows = rows.Where(row => row.Invites);
        }

        return await rows
            .Join(
                database.Sessions.Where(session => session.UserId == userId && session.LastUsedAt > sessionsSince),
                row => row.SessionId,
                session => session.Id,
                (row, _) => row)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Sends one device its payload. A device the push service dropped (404 or 410) is deleted. Returns the outcome, so
    /// the caller logs it; a dropped device is already logged by <see cref="DropAsync"/>.
    /// </summary>
    public async Task<PushOutcome> SendToAsync(PushSubscription device, VapidKeys keys, byte[] payload, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        var outcome = await sender.SendAsync(new PushTarget(device.Endpoint, device.P256dh, device.Auth), keys, payload, timeToLive, cancellationToken);
        if (outcome == PushOutcome.Gone)
        {
            await DropAsync(device.Id, cancellationToken);
        }

        return outcome;
    }

    private Task<VapidKeys?> ReadKeysAsync(CancellationToken cancellationToken) =>
        database.PushKeys.AsNoTracking()
            .Where(row => row.Id == PushKey.SingleId)
            .Select(row => new VapidKeys(row.PublicKey, row.PrivateKey))
            .FirstOrDefaultAsync(cancellationToken);
}
