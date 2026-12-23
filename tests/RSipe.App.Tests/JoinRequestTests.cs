using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.JoinRequests;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.Tests;

// The request to join: the open POST from the landing page, and the admin's answer to it. The push and the list mail
// about requests are in JoinRequestNoticeTests. See docs/features/join-requests.md.
public sealed class JoinRequestTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Sanne = "sanne@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized)]
    [InlineData(true, HttpStatusCode.Forbidden)]
    public async Task Answer_AndList_NotByTheAdmin_AreRefused_AndKeepTheRequest(bool signedIn, HttpStatusCode expected)
    {
        await SendAsync();
        var id = (await StoredAsync()).Single().Id;
        var client = signedIn ? _app.ClientWithSession(await _app.SignInAsync(Mia)) : _app.NewClient();

        Assert.Equal(expected, (await client.DeleteAsync(AccountPaths.JoinRequest(id), Token)).StatusCode);
        Assert.Equal(expected, (await client.PostAsync(AccountPaths.ApproveJoinRequest(id), content: null, Token)).StatusCode);
        Assert.Equal(expected, (await client.GetAsync(AccountPaths.People, Token)).StatusCode);

        Assert.Single(await StoredAsync());
        Assert.Empty(await _app.WithDatabaseAsync(database => database.Invites.ToListAsync(Token)));
    }

    [Fact]
    public async Task Decline_DeletesTheRequest_WithoutAMail()
    {
        await SendAsync();
        var id = (await StoredAsync()).Single().Id;
        var mails = _app.Mail.Sent.Count;

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(AccountPaths.JoinRequest(id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(AccountPaths.JoinRequest(id), Token)).StatusCode);

        Assert.Empty(await StoredAsync());
        Assert.Equal(mails, _app.Mail.Sent.Count);
    }

    [Fact]
    public async Task Send_Returns202WithoutContent_AndStoresTheCleanedRequest()
    {
        var response = await SendAsync("  San​ne ", "Sanne@Example.com", "Hi!\r\nIt is me.", "nl");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
        var stored = (await StoredAsync()).Single();
        Assert.Equal(("Sanne", Sanne, "Hi!\nIt is me.", MailLanguage.Nl), (stored.Name, stored.Email, stored.Note, stored.Language));
    }

    [Theory]
    [InlineData(Mia)]
    [InlineData(AppFactory.AdminEmail)]
    [InlineData("invited@example.com")]
    public async Task Send_ForAnAddressThatIsKnown_GivesTheAnswerOfANewOne(string email)
    {
        await InviteAsync("Ans", "invited@example.com");

        var known = await SendAsync(email: email);
        var fresh = await SendAsync(email: Sanne);

        Assert.Equal((HttpStatusCode.Accepted, HttpStatusCode.Accepted), (known.StatusCode, fresh.StatusCode));
        Assert.Empty(await known.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task Send_AnAddressThatAskedAlready_KeepsTheFirstRequest()
    {
        await SendAsync(note: "First.");

        var again = await SendAsync("Someone else", "SANNE@example.com", "Second.");

        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);
        Assert.Equal("First.", (await StoredAsync()).Single().Note);
    }

    [Fact]
    public async Task Send_TwoAtOnceForOneAddress_LeaveOne_WithoutAnError()
    {
        var answers = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => SendAsync()));

        Assert.All(answers, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Send_WithTheHiddenFieldFilled_Returns202_AndStoresNothing()
    {
        var response = await PostAsync(_app.NewClient(), new JoinRequestRequest("Sanne", Sanne, "Mia", "", "en", "https://example.com"));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_WithoutAMatchingName_StoresNothingSendsNothing_AndTheAddressCanAskAgain()
    {
        var mails = _app.Mail.Sent.Count;
        var pushes = _app.Push.Sent.Snapshot().Length;

        var dropped = await SendAsync(knows: "Nobody Here");

        Assert.Equal(HttpStatusCode.Accepted, dropped.StatusCode);
        Assert.Empty(await StoredAsync());
        Assert.Equal(mails, _app.Mail.Sent.Count);
        Assert.Equal(pushes, _app.Push.Sent.Snapshot().Length);

        // Nothing was stored for the address, so a second request with a name that matches goes through.
        await SendAsync();
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Send_TheNameOfAMemberWhoLeft_StoresNothing()
    {
        // The leave flow clears the name, so the row is seeded with its name kept: without the filter on
        // LeftAt the name would match and the request would be stored.
        await _app.WithDatabaseAsync(database =>
        {
            database.Users.Add(new User { DisplayName = "Noor", Email = "noor@example.com", LeftAt = _app.Clock.GetUtcNow().UtcDateTime });
            return database.SaveChangesAsync(Token);
        });

        var response = await SendAsync(knows: "Noor");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_TheNameOnAnOpenInvite_StoresNothing()
    {
        await InviteAsync("Ans", "invited@example.com");

        var response = await SendAsync(knows: "Ans");

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_DroppedRequests_CountForTheDaysLimit()
    {
        var client = _app.NewClient("198.51.100.9");
        for (var i = 0; i < JoinRequestEndpoints.PerClient; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await PostAsync(client, new JoinRequestRequest("Sanne", $"d{i}@example.com", "Nobody Here", "", "en"))).StatusCode);
        }

        var refused = await PostAsync(client, new JoinRequestRequest("Sanne", Sanne, "Mia", "", "en"));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_AMatchANonMatchAndARepeat_GetTheSameAnswer()
    {
        var match = await SendAsync(email: "match@example.com");
        var noMatch = await SendAsync(email: "nomatch@example.com", knows: "Nobody Here");
        var repeat = await SendAsync(email: "match@example.com");

        foreach (var response in new[] { match, noMatch, repeat })
        {
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
        }

        var headers = (HttpResponseMessage response) => response.Headers.Select(header => header.Key).Order().ToArray();
        Assert.Equal(headers(match), headers(noMatch));
        Assert.Equal(headers(match), headers(repeat));
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Send_WithAMatchingName_StoresTheNameAsTyped_AndThePeoplePageShowsIt()
    {
        await SendAsync(knows: "mia jansen");

        Assert.Equal("mia jansen", (await StoredAsync()).Single().Knows);
        Assert.Equal("mia jansen", (await PeopleAsync()).Requests.Single().Knows);
    }

    [Fact]
    public async Task People_ARequestFromBeforeTheCheckQuestion_HasNoKnownName()
    {
        await _app.WithDatabaseAsync(database =>
        {
            database.JoinRequests.Add(new JoinRequest { Name = "Old", Email = "old@example.com", Language = MailLanguage.En, CreatedAt = _app.Clock.GetUtcNow().UtcDateTime });
            return database.SaveChangesAsync(Token);
        });

        Assert.Null((await PeopleAsync()).Requests.Single().Knows);
    }

    [Theory]
    [InlineData("", Sanne, "Mia", "", "en", "name", null)]
    [InlineData("Sanne", "not-an-address", "Mia", "", "en", "email", null)]
    [InlineData("Sanne", Sanne, "", "", "en", "knows", null)]
    [InlineData("Sanne", Sanne, "Mia", "", "de", "language", null)]
    [InlineData("see www.example.com", Sanne, "Mia", "", "en", "name", "link")]
    [InlineData("Sanne", Sanne, "see www.example.com", "", "en", "knows", "link")]
    [InlineData("Sanne", Sanne, "Mia", "Write to spam@example.com", "en", "note", "email")]
    [InlineData("Sanne", Sanne, "Mia", "Call 06 12345678 now", "en", "note", "phone")]
    public async Task Send_Refused_Returns400NamingTheField_AndStoresNothing(string name, string email, string knows, string note, string language, string field, string? kind)
    {
        var response = await SendAsync(name, email, note, language, knows);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var refusal = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.JoinRefusal, Token);
        Assert.Equal((field, kind), (refusal!.Field, refusal.Kind));
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_AMessageTooLong_Returns400()
    {
        var response = await SendAsync(note: new string('a', JoinRequestRules.NoteMax + 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_AsAForm_IsRefused_AndStoresNothing()
    {
        var response = await _app.NewClient().PostAsync(AccountPaths.JoinRequests, LoginKit.FormBody(), Token);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Send_FourthFromOneClientInADay_Returns429_UntilTheDayIsOver()
    {
        var client = _app.NewClient("198.51.100.7");
        for (var i = 0; i < JoinRequestEndpoints.PerClient; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await PostAsync(client, Request($"p{i}@example.com"))).StatusCode);
        }

        var refused = await PostAsync(client, Request(Sanne));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(TimeSpan.FromDays(1), refused.Headers.RetryAfter!.Delta);
        Assert.Equal(JoinRequestEndpoints.PerClient, (await StoredAsync()).Count);

        _app.Clock.Advance(TimeSpan.FromDays(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.Accepted, (await PostAsync(client, Request(Sanne))).StatusCode);
    }

    [Fact]
    public async Task Send_OverTheTotalOfADay_Returns429_ForAnyClient()
    {
        for (var i = 0; i < JoinRequestEndpoints.Total; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await PostAsync(_app.NewClient($"198.51.100.{i + 10}"), Request($"p{i}@example.com"))).StatusCode);
        }

        var refused = await PostAsync(_app.NewClient("198.51.100.200"), Request(Sanne));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(JoinRequestEndpoints.Total, (await StoredAsync()).Count);
    }

    [Fact]
    public async Task People_ListsRequestsOldestFirst_AndSaysWhichAddressIsKnown()
    {
        await InviteAsync("Ans", "invited@example.com");
        await SendAsync("Mia", Mia);
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        await SendAsync("Ans", "invited@example.com");
        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        await SendAsync("Sanne", Sanne, "Hi.");

        var requests = (await PeopleAsync()).Requests;

        Assert.Equal(["Mia", "Ans", "Sanne"], requests.Select(request => request.Name));
        Assert.Equal([(true, false), (false, true), (false, false)], requests.Select(request => (request.Member, request.Invited)));
        Assert.Equal(("Hi.", DateTimeKind.Utc), (requests[2].Note, requests[2].CreatedAt.Kind));
    }

    [Fact]
    public async Task Approve_InvitesWithNameAddressAndLanguage_AndDeletesTheRequest()
    {
        await SendAsync(language: "nl");

        var response = await ApproveAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var mail = await _app.Mail.WaitForAsync(Sanne);
        Assert.Equal("Admin nodigt je uit voor RSipe", mail.Subject);
        var invite = (await PeopleAsync()).Invites.Single();
        Assert.Equal(("Sanne", Sanne), (invite.Name, invite.Email));
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Approve_AnUnknownRequest_Returns404()
    {
        var response = await _admin.PostAsync(AccountPaths.ApproveJoinRequest(99), content: null, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Approve_OverTheDaysMails_Returns429_AndChangesNothing(bool invitedAlready)
    {
        if (invitedAlready)
        {
            await InviteAsync("Sanne", Sanne);
        }
        await SendAsync();
        await _app.WithDatabaseAsync(database =>
        {
            database.SentMails.AddRange(Enumerable.Range(0, MailBudget.PerDay)
                .Select(_ => new SentMail { Kind = SentMailKind.Invite, SentAt = _app.Clock.GetUtcNow().UtcDateTime }));
            return database.SaveChangesAsync(Token);
        });

        var response = await ApproveAsync();

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.NotNull(response.Headers.RetryAfter);
        Assert.Single(await StoredAsync());
        Assert.Equal(invitedAlready ? 1 : 0, (await PeopleAsync()).Invites.Length);
    }

    [Fact]
    public async Task Approve_WhenTheMailFails_Returns503_AndTheInviteStays()
    {
        await SendAsync();
        _app.Mail.Fail = true;

        var response = await ApproveAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(Sanne, (await PeopleAsync()).Invites.Single().Email);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Approve_AMembersRequest_Returns409_AndKeepsIt()
    {
        await SendAsync("Mia", Mia);

        var response = await ApproveAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Approve_WithAnOpenInvite_SendsThatInviteAgain_AndDeletesTheRequest()
    {
        await InviteAsync("Ans", Sanne);
        await SendAsync();

        var response = await ApproveAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await _app.Mail.WaitForAsync(Sanne, count: 2);
        Assert.Equal("Ans", (await PeopleAsync()).Invites.Single().Name);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Invite_ByHand_RemovesTheRequestOfThatAddress()
    {
        await SendAsync();
        await SendAsync("Other", "other@example.com");

        await InviteAsync("Sanne", "SANNE@example.com");

        Assert.Equal("other@example.com", (await StoredAsync()).Single().Email);
    }

    [Fact]
    public async Task Sweep_DeletesARequestAfter30Days_AndNotBefore()
    {
        await SendAsync();
        var service = _app.Services.GetRequiredService<JoinRequestService>();

        _app.Clock.Advance(JoinRequestNoticeOrchestrator.Keep - TimeSpan.FromMinutes(1));
        await service.SweepOnceAsync(Token);
        Assert.Single(await StoredAsync());

        _app.Clock.Advance(TimeSpan.FromMinutes(1));
        await service.SweepOnceAsync(Token);
        Assert.Empty(await StoredAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Leave_TakesTheRequestOfTheAddressAlong(bool byAdmin)
    {
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        await SendAsync("Mia", Mia);
        await SendAsync();
        var miaId = (await PeopleAsync()).Members.Single(member => member.Name == "Mia").Id;

        var response = byAdmin
            ? await _admin.DeleteAsync(AccountPaths.Member(miaId), Token)
            : await mia.DeleteAsync(AccountPaths.Me, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(Sanne, (await StoredAsync()).Single().Email);
    }

    [Fact]
    public async Task Me_GivesTheNumberOfRequestsToTheAdminOnly()
    {
        var mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        await SendAsync();
        await SendAsync("Other", "other@example.com");

        Assert.Equal((2, 0), ((await MeAsync(_admin)).JoinRequests, (await MeAsync(mia)).JoinRequests));
    }

    private static JoinRequestRequest Request(string email) => new("Sanne", email, "Mia", "", "en");

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, JoinRequestRequest request) =>
        client.PostAsJsonAsync(AccountPaths.JoinRequests, request, RSipeJsonContext.Default.JoinRequestRequest, Token);

    private Task<HttpResponseMessage> SendAsync(string name = "Sanne", string email = Sanne, string note = "", string language = "en", string knows = "Mia") =>
        PostAsync(_app.NewClient(), new JoinRequestRequest(name, email, knows, note, language));

    private async Task<HttpResponseMessage> ApproveAsync()
    {
        var id = (await StoredAsync()).Single().Id;
        return await _admin.PostAsync(AccountPaths.ApproveJoinRequest(id), content: null, Token);
    }

    private async Task InviteAsync(string name, string email)
    {
        var response = await _admin.PostAsJsonAsync(
            AccountPaths.Invites, new InviteRequest(name, email, MailLanguage.En), RSipeJsonContext.Default.InviteRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<PeopleList> PeopleAsync() =>
        (await _admin.GetFromJsonAsync(AccountPaths.People, RSipeJsonContext.Default.PeopleList, Token))!;

    private static async Task<Me> MeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token))!;

    private Task<List<JoinRequest>> StoredAsync() =>
        _app.WithDatabaseAsync(database => database.JoinRequests.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Token));
}
