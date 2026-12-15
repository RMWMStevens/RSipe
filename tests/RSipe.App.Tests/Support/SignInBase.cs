using RSipe.App.Login;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The app (login on) with one member, Mia, and the stranger's address of the sign-in tests. Each test class starts
/// from it, so every test gets a fresh app.
/// </summary>
public abstract class SignInBase : IAsyncLifetime
{
    protected const string Mia = "mia@example.com";
    protected const string Stranger = "stranger@example.com";

    protected readonly AppFactory _app = new() { LoginEnabled = true };

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // Adds the day's mails, the first one <paramref name="firstAgo"/> ago and one more each minute after it.
    protected Task<int> UseUpTheDaysMailsAsync(TimeSpan firstAgo) =>
        _app.WithDatabaseAsync(async database =>
        {
            for (var i = 0; i < MailBudget.PerDay; i++)
            {
                database.SentMails.Add(new SentMail { Kind = SentMailKind.Invite, SentAt = _app.Clock.GetUtcNow().UtcDateTime - firstAgo + TimeSpan.FromMinutes(i) });
            }
            return await database.SaveChangesAsync(Token);
        });
}
