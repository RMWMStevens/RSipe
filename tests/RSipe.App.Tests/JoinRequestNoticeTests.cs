using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.JoinRequests;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;
using RSipe.Lib.Push;
using static RSipe.App.Tests.Support.PushKit;

namespace RSipe.App.Tests;

// How the admin hears about a request to join: a push to their devices with that switch on, and a list mail for the
// requests no push service took a notification for. The push is sent in the background, after the 202, so a test waits
// for it. See docs/features/join-requests.md.
public sealed class JoinRequestNoticeTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Phone = "https://fcm.googleapis.com/fcm/send/synthetic-admin-phone";
    private const string Tablet = "https://fcm.googleapis.com/fcm/send/synthetic-admin-tablet";
    private const string MiaPhone = "https://fcm.googleapis.com/fcm/send/synthetic-mia";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;
    private int _adminMails;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _admin = await AdminDeviceAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task NewRequest_PushesToTheAdminsDevicesWithTheSwitchOn_AndNoOther()
    {
        await _admin.SubscribeAsync(Subscription(Phone, minutes: null, joinRequests: true));
        var tablet = await AdminDeviceAsync();
        await tablet.SubscribeAsync(Subscription(Tablet, invites: true));
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        await mia.SubscribeAsync(Subscription(MiaPhone, joinRequests: true));

        await SendAsync("Sanne", "sanne@example.com");
        await WaitForToldAsync("sanne@example.com");

        var push = Assert.Single(_app.Push.Sent.Snapshot());
        Assert.Equal((Phone, "Join request", "Sanne wants to join RSipe."), (push.Target.Endpoint, push.Title, push.Body));
        Assert.Contains("\"/app/people\"", push.Json, StringComparison.Ordinal);
        Assert.Contains(JoinRequestNoticeText.Tag, push.Json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecondRequest_NamesTheNewestAndTheOthers_InTheDevicesLanguage()
    {
        await _admin.SubscribeAsync(Subscription(Phone, language: "nl", joinRequests: true));
        await SendAsync("Ans", "ans@example.com");
        await WaitForToldAsync("ans@example.com");

        await SendAsync("Sanne", "sanne@example.com");
        await WaitForToldAsync("sanne@example.com");

        var push = _app.Push.Sent.Snapshot()[^1];
        Assert.Equal(("Aanvraag om mee te doen", "Sanne en nog 1 ander willen meedoen met RSipe."), (push.Title, push.Body));
    }

    [Theory]
    [InlineData("en", 0, "Sanne wants to join RSipe.")]
    [InlineData("en", 1, "Sanne and 1 other want to join RSipe.")]
    [InlineData("en", 2, "Sanne and 2 others want to join RSipe.")]
    [InlineData("nl", 0, "Sanne wil meedoen met RSipe.")]
    [InlineData("nl", 2, "Sanne en 2 anderen willen meedoen met RSipe.")]
    public void Body_CountsTheOthers(string language, int others, string expected) =>
        Assert.Equal(expected, JoinRequestNoticeText.Body(language, "Sanne", others));

    [Fact]
    public async Task PushThatNoServiceTakes_LeavesTheRequestForTheList()
    {
        await _admin.SubscribeAsync(Subscription(Phone, joinRequests: true));
        _app.Push.Outcome = PushOutcome.Failed;

        await SendAsync("Sanne", "sanne@example.com");
        await WaitForPushesAsync(1);
        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Grace);
        await SweepAsync();

        Assert.Single(Lists());
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task RequestThatAPushServiceTook_IsInNoList()
    {
        await _admin.SubscribeAsync(Subscription(Phone, joinRequests: true));
        await SendAsync("Sanne", "sanne@example.com");
        await WaitForToldAsync("sanne@example.com");

        _app.Clock.Advance(TimeSpan.FromDays(1));
        await SweepAsync();

        Assert.Empty(Lists());
    }

    [Fact]
    public async Task List_NamesTheRequestsWithTheirMessagesAndALink_InTheAdminsLanguage_AndEachOnce()
    {
        await _app.WithDatabaseAsync(database => database.Users
            .Where(user => user.Email == AppFactory.AdminEmail)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.MailLanguage, MailLanguage.Nl), Token));
        await SendAsync("Sanne", "sanne@example.com", "I am your cousin.");
        await SendAsync("Ans", "ans@example.com");

        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Grace);
        await SweepAsync();
        _app.Clock.Advance(JoinRequestNoticeOrchestrator.ListInterval);
        await SweepAsync();

        var mail = Assert.Single(Lists());
        Assert.Equal("Aanvragen om mee te doen met RSipe", mail.Subject);
        Assert.Contains("Sanne (sanne@example.com)\nI am your cousin.", mail.Body, StringComparison.Ordinal);
        Assert.Contains("Ans (ans@example.com)", mail.Body, StringComparison.Ordinal);
        Assert.Contains("https://rsipe.com/app/people", mail.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_WaitsForTheGrace()
    {
        await SendAsync("Sanne", "sanne@example.com");

        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Grace - TimeSpan.FromSeconds(1));
        await SweepAsync();

        Assert.Empty(Lists());
    }

    [Fact]
    public async Task List_GoesAtMost3TimesADay_At8HoursApart()
    {
        await SendAsync("Sanne", "p0@example.com");
        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Grace);
        await SweepAsync();
        Assert.Single(Lists());

        // Each list waits for 8 hours since the one before, and takes what came in since.
        var sent = new List<int>();
        for (var i = 1; i < 4; i++)
        {
            await SendAsync("Sanne", $"p{i}@example.com");
            _app.Clock.Advance(JoinRequestNoticeOrchestrator.ListInterval - TimeSpan.FromMinutes(1));
            await SweepAsync();
            sent.Add(Lists().Count);
            _app.Clock.Advance(TimeSpan.FromMinutes(1));
            await SweepAsync();
            sent.Add(Lists().Count);
        }

        Assert.Equal([1, 2, 2, 3, 3, 4], sent);
        Assert.All(Lists(), mail => Assert.Single(mail.Body.Split('\n'), line => line.StartsWith("Sanne (", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task List_DoesNotGo_While5MailsWentOutInTheLastDay_AndGoesLater()
    {
        await _app.WithDatabaseAsync(database =>
        {
            database.SentMails.AddRange(Enumerable.Range(0, JoinRequestNoticeOrchestrator.ListMailLimit)
                .Select(_ => new SentMail { Kind = SentMailKind.Invite, SentAt = _app.Clock.GetUtcNow().UtcDateTime }));
            return database.SaveChangesAsync(Token);
        });
        await SendAsync("Sanne", "sanne@example.com");

        _app.Clock.Advance(TimeSpan.FromHours(1));
        await SweepAsync();
        Assert.Empty(Lists());

        _app.Clock.Advance(TimeSpan.FromDays(1));
        await SweepAsync();
        Assert.Single(Lists());
    }

    [Fact]
    public async Task List_CountsForTheDaysMails()
    {
        await SendAsync("Sanne", "sanne@example.com");

        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Grace);
        await SweepAsync();

        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.SentMails.CountAsync(row => row.Kind == SentMailKind.JoinRequestList, Token)));
    }

    [Fact]
    public async Task List_ThatFails_KeepsTheRequests_ForALaterList()
    {
        await SendAsync("Sanne", "sanne@example.com");
        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Grace);
        _app.Mail.Fail = true;
        await SweepAsync();

        _app.Mail.Fail = false;
        _app.Clock.Advance(JoinRequestNoticeOrchestrator.ListInterval);
        await SweepAsync();

        Assert.Single(Lists());
        Assert.Single(await StoredAsync());
    }

    // A device of the admin: a session of its own.
    private async Task<HttpClient> AdminDeviceAsync()
    {
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        return _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail, ++_adminMails));
    }

    private async Task SendAsync(string name, string email, string note = "")
    {
        var response = await _app.NewClient().PostAsJsonAsync(
            AccountPaths.JoinRequests, new JoinRequestRequest(name, email, note, "en"), RSipeJsonContext.Default.JoinRequestRequest, Token);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    private Task SweepAsync() => _app.Services.GetRequiredService<JoinRequestService>().SweepOnceAsync(Token);

    private List<OutgoingMail> Lists() =>
        [.. _app.Mail.Sent.Where(mail => mail.To == AppFactory.AdminEmail && mail.Body.Contains("/app/people", StringComparison.Ordinal))];

    private Task<List<JoinRequest>> StoredAsync() =>
        _app.WithDatabaseAsync(database => database.JoinRequests.AsNoTracking().ToListAsync(Token));

    private Task WaitForPushesAsync(int count) => WaitAsync(() => Task.FromResult(_app.Push.Sent.Count >= count), $"{count} pushes");

    private Task WaitForToldAsync(string email) => WaitAsync(
        () => _app.WithDatabaseAsync(database => database.JoinRequests.AnyAsync(row => row.Email == email && row.ToldAt != null, Token)),
        "the request to be told");

    private static async Task WaitAsync(Func<Task<bool>> done, string what)
    {
        var limit = TimeSpan.FromSeconds(10);
        var deadline = DateTime.UtcNow + limit;
        while (!await done())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Waited {limit.TotalSeconds} s for {what}.");
            }

            await Task.Delay(20, Token);
        }
    }
}
