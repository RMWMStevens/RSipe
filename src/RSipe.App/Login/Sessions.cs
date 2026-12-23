using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Login;

/// <summary>
/// Starts and ends sessions. A session is a random token: the browser keeps it in the cookie
/// <see cref="CookieName"/>, the database keeps only its hash. It ends <see cref="Lifetime"/> after
/// its last use, and <see cref="MaxAge"/> after it started, whichever comes first
/// (<see cref="SessionAge"/>).
/// </summary>
public sealed class Sessions(RSipeDbContext database, TimeProvider clock)
{
    public const string Scheme = "Session";

    /// <summary>
    /// The <c>__Host-</c> prefix makes the browser accept it only with <c>Secure</c>, <c>Path=/</c>
    /// and no domain, so no other site or subdomain can set it.
    /// </summary>
    public const string CookieName = "__Host-rsipe-session";

    /// <summary>The claim with the session's row id, for "sign out".</summary>
    public const string SessionIdClaim = "rsipe:session";

    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(180);

    /// <summary>A session ends this long after it started, also when it is used every day.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(365);

    /// <summary>A session's last use is written at most this often.</summary>
    public static readonly TimeSpan WriteInterval = TimeSpan.FromDays(1);

    /// <summary>
    /// Starts a session for <paramref name="userId"/> and returns its row id and token. Also deletes
    /// the sessions of anyone that ended, so a device that never comes back leaves no row behind.
    /// </summary>
    public async Task<NewSession> StartAsync(int userId, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await database.Sessions.Ended(now).ExecuteDeleteAsync(cancellationToken);

        var token = Secrets.NewToken();
        var session = new Session { UserId = userId, TokenHash = Secrets.Hash(token), CreatedAt = now, LastUsedAt = now };
        database.Sessions.Add(session);
        await database.SaveChangesAsync(cancellationToken);
        return new NewSession(session.Id, token);
    }

    public Task<int> EndAsync(int sessionId, CancellationToken cancellationToken) =>
        database.Sessions.Where(session => session.Id == sessionId).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Ends every session of the user at once; returns how many there were.</summary>
    public Task<int> EndAllAsync(int userId, CancellationToken cancellationToken) =>
        database.Sessions.Where(session => session.UserId == userId).ExecuteDeleteAsync(cancellationToken);

    /// <summary>Sets the cookie, or sets it again with a new expiry after a use.</summary>
    public static void SetCookie(HttpResponse response, string token) => response.Cookies.Append(CookieName, token, CookieOptions());

    public static void ClearCookie(HttpResponse response) => response.Cookies.Delete(CookieName, CookieOptions());

    // Strict, so the browser never sends it with a call that another site starts.
    private static CookieOptions CookieOptions() => new()
    {
        Path = "/",
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        MaxAge = Lifetime,
        IsEssential = true,
    };
}
