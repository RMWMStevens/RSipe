using RSipe.DAL.Entities;

namespace RSipe.App.Login;

/// <summary>
/// When a session is over: not used for <see cref="Sessions.Lifetime"/>, or started <see cref="Sessions.MaxAge"/> ago. The
/// one rule for the sign-in check, the push senders and the clean-up, in a query and for a row already read.
/// </summary>
public static class SessionAge
{
    /// <summary>Returns true when a session with these times is over at <paramref name="now"/>.</summary>
    public static bool HasEnded(DateTime createdAt, DateTime lastUsedAt, DateTime now) =>
        lastUsedAt <= now - Sessions.Lifetime || createdAt <= now - Sessions.MaxAge;

    /// <summary>The sessions that are still good at <paramref name="now"/>.</summary>
    public static IQueryable<Session> Alive(this IQueryable<Session> sessions, DateTime now)
    {
        var usedAfter = now - Sessions.Lifetime;
        var startedAfter = now - Sessions.MaxAge;
        return sessions.Where(session => session.LastUsedAt > usedAfter && session.CreatedAt > startedAfter);
    }

    /// <summary>The sessions that are over at <paramref name="now"/>, to delete.</summary>
    public static IQueryable<Session> Ended(this IQueryable<Session> sessions, DateTime now)
    {
        var usedAfter = now - Sessions.Lifetime;
        var startedAfter = now - Sessions.MaxAge;
        return sessions.Where(session => session.LastUsedAt <= usedAfter || session.CreatedAt <= startedAfter);
    }
}
