using System.Net.Http.Headers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using RSipe.App.ClientErrors;
using RSipe.App.Login;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Health;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Sessions, deny by default, and calls from other sites.
public sealed class SessionTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task SignIn_SetsAStrictHostCookieFor180Days()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);

        var response = await _app.NewClient().VerifyAsync(Mia, code);

        var cookie = SetCookieHeaderValue.ParseList(response.Headers.GetValues(HeaderNames.SetCookie).ToList()).Single();
        Assert.Equal("__Host-rsipe-session", cookie.Name.ToString());
        Assert.Equal(43, cookie.Value.Length);
        Assert.True(cookie.Secure);
        Assert.True(cookie.HttpOnly);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/", cookie.Path.ToString());
        Assert.Null(cookie.Domain.Value);
        Assert.Equal(TimeSpan.FromDays(180), cookie.MaxAge);
    }

    [Fact]
    public async Task Session_StoredOnlyAsHash()
    {
        var token = await _app.SignInAsync(Mia);

        var session = await _app.WithDatabaseAsync(database => database.Sessions.SingleAsync(Token));

        Assert.Equal(Secrets.Hash(token), session.TokenHash);
        Assert.DoesNotContain(token, session.TokenHash, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Session_EachUseExtendsIt_EndsAfter180DaysWithoutUse()
    {
        var token = await _app.SignInAsync(Mia);
        var client = _app.ClientWithSession(token);

        _app.Clock.Advance(TimeSpan.FromDays(179));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(AccountPaths.Me, Token)).StatusCode);
        _app.Clock.Advance(TimeSpan.FromDays(179));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(AccountPaths.Me, Token)).StatusCode);
        _app.Clock.Advance(TimeSpan.FromDays(180));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Sessions.CountAsync(Token)));
    }

    [Fact]
    public async Task Session_UseWritesAtMostOnceADay_AndRenewsTheCookie()
    {
        var token = await _app.SignInAsync(Mia);
        var client = _app.ClientWithSession(token);
        var signedIn = _app.Clock.GetUtcNow().UtcDateTime;

        _app.Clock.Advance(TimeSpan.FromHours(23));
        var sameDay = await client.GetAsync(AccountPaths.Me, Token);
        Assert.Equal(signedIn, await LastUsedAsync());
        Assert.False(sameDay.Headers.Contains(HeaderNames.SetCookie));

        _app.Clock.Advance(TimeSpan.FromHours(2));
        var nextDay = await client.GetAsync(AccountPaths.Me, Token);
        Assert.Equal(signedIn.AddHours(25), await LastUsedAsync());
        Assert.Equal(token, LoginKit.SessionTokenIn(nextDay));
        var user = await _app.WithDatabaseAsync(database => database.Users.SingleAsync(row => row.Email == Mia, Token));
        Assert.Equal(signedIn.AddHours(25), user.LastActiveAt);
    }

    // The cookie goes with every file too (Path=/), but only an API call looks the session up.
    [Fact]
    public async Task Session_IsNotLookedUpForFiles()
    {
        var client = _app.ClientWithSession(await _app.SignInAsync(Mia));
        var signedIn = _app.Clock.GetUtcNow().UtcDateTime;
        _app.Clock.Advance(TimeSpan.FromDays(2));

        var page = await client.GetAsync(new Uri("/app/", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.False(page.Headers.Contains(HeaderNames.SetCookie));
        Assert.Equal(signedIn, await LastUsedAsync());
    }

    [Fact]
    public async Task Session_EndsAYearAfterItStarted_AlsoWhenUsedRecently()
    {
        var client = _app.ClientWithSession(await _app.SignInAsync(Mia));

        foreach (var days in new[] { 179, 179, 6 })
        {
            _app.Clock.Advance(TimeSpan.FromDays(days));
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(AccountPaths.Me, Token)).StatusCode);
        }

        // Day 365, a day after the last use.
        _app.Clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Sessions.CountAsync(Token)));
    }

    // A device that never comes back leaves no session row: the next sign-in deletes ended sessions.
    [Theory]
    [InlineData(181, false)]
    [InlineData(365, true)]
    public async Task SignIn_DeletesSessionsThatEnded(int daysLater, bool usedJustNow)
    {
        await _app.SignInAsync(Mia);
        _app.Clock.Advance(TimeSpan.FromDays(daysLater));
        if (usedJustNow)
        {
            var now = _app.Clock.GetUtcNow().UtcDateTime;
            await _app.WithDatabaseAsync(database => database.Sessions.ExecuteUpdateAsync(set => set.SetProperty(session => session.LastUsedAt, now), Token));
        }

        await _app.SignInAsync(AppFactory.AdminEmail);

        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.Sessions.CountAsync(Token)));
    }

    // Two days later, so a use of the old session would set its cookie again: only the new cookie goes out.
    [Theory]
    [InlineData(Mia, 2)]
    [InlineData(AppFactory.AdminEmail, 1)]
    public async Task SignIn_EndsTheSessionTheBrowserHad(string email, int mailNumber)
    {
        var first = await _app.SignInAsync(Mia);
        var browser = _app.ClientWithSession(first);
        _app.Clock.Advance(TimeSpan.FromDays(2));
        var code = await _app.AskAndReadCodeAsync(email, mailNumber);

        var response = await browser.VerifyAsync(email, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(response.Headers.GetValues(HeaderNames.SetCookie));
        var second = LoginKit.SessionTokenIn(response);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.ClientWithSession(first).GetAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _app.ClientWithSession(second).GetAsync(AccountPaths.Me, Token)).StatusCode);
    }

    // The browser drops its HTTP cache, which holds the photos the member saw.
    [Theory]
    [InlineData("POST", AccountPaths.SignOut)]
    [InlineData("POST", AccountPaths.SignOutEverywhere)]
    [InlineData("DELETE", AccountPaths.Me)]
    public async Task SignOutAndLeaving_ClearTheBrowsersCache(string method, string path)
    {
        var client = _app.ClientWithSession(await _app.SignInAsync(Mia));

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("\"cache\"", Assert.Single(response.Headers.GetValues("Clear-Site-Data")));
    }

    [Fact]
    public async Task Bearer_WorksLikeTheCookie()
    {
        var token = await _app.SignInAsync(Mia);
        var client = _app.NewClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var me = await client.GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token);

        Assert.Equal(Mia, me!.Email);
    }

    [Theory]
    [InlineData("not-a-session")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task UnknownToken_Returns401(string token)
    {
        var response = await _app.ClientWithSession(token).GetAsync(AccountPaths.Me, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignOut_EndsOnlyThisSession()
    {
        var phone = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var laptop = _app.ClientWithSession(await _app.SignInAsync(Mia, mailNumber: 2));

        var signOut = await phone.PostAsync(AccountPaths.SignOut, content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Contains(signOut.Headers.GetValues(HeaderNames.SetCookie), value => value.StartsWith("__Host-rsipe-session=;", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.GetAsync(AccountPaths.Me, Token)).StatusCode);
    }

    [Fact]
    public async Task SignOutEverywhere_EndsEverySessionAtOnce()
    {
        var phone = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var laptop = _app.ClientWithSession(await _app.SignInAsync(Mia, mailNumber: 2));

        var signOut = await phone.PostAsync(AccountPaths.SignOutEverywhere, content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await laptop.GetAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.GetAsync(AccountPaths.Me, Token)).StatusCode);
    }

    // Every mapped API endpoint needs a session, except the ones in open.
    [Fact]
    public async Task EveryApiEndpoint_WithoutSession_Returns401_ExceptTheOpenOnes()
    {
        (string Method, string Route)[] open =
        [
            ("GET", HealthResponse.Path),
            ("POST", AccountPaths.Code),
            ("GET", AccountPaths.CodeStatusRoute),
            ("POST", AccountPaths.Verify),
            ("POST", AccountPaths.JoinRequests),
            ("POST", ClientErrorEndpoints.Path),
            ("GET", DevelopmentSignIn.SignInPath),
            ("GET", DevelopmentSignIn.SignOutPath),
        ];
        var endpoints = _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/api", StringComparison.Ordinal) == true)
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(method => (Method: method, Route: endpoint.RoutePattern.RawText!)))
            .ToList();
        Assert.Contains(("DELETE", "/api/v1/people/members/{id:int}"), endpoints);
        Assert.Contains(("GET", RecipePaths.Recipes + "/"), endpoints);

        var client = _app.NewClient();
        foreach (var (method, route) in endpoints.Except(open))
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), route.Replace("{id:int}", "1", StringComparison.Ordinal).Replace("{variationId:int}", "1", StringComparison.Ordinal).Replace("{userId:int}", "1", StringComparison.Ordinal).Replace("{revisionId:int}", "1", StringComparison.Ordinal));
            var response = await client.SendAsync(request, Token);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {route} answered {(int)response.StatusCode}");
        }
    }

    [Theory]
    [InlineData("GET", AccountPaths.People)]
    [InlineData("POST", AccountPaths.Invites)]
    [InlineData("POST", "/api/v1/people/invites/1/send")]
    [InlineData("DELETE", "/api/v1/people/invites/1")]
    [InlineData("DELETE", "/api/v1/people/members/1")]
    [InlineData("POST", "/api/v1/people/requests/1/approve")]
    [InlineData("DELETE", "/api/v1/people/requests/1")]
    public async Task AdminEndpoints_Member_Returns403(string method, string path)
    {
        var client = _app.ClientWithSession(await _app.SignInAsync(Mia));

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // A form on another site can post without the browser asking first; JSON can't.
    [Theory]
    [InlineData(AccountPaths.Code, false)]
    [InlineData(AccountPaths.Verify, false)]
    [InlineData(AccountPaths.SignOut, true)]
    [InlineData(AccountPaths.SignOutEverywhere, true)]
    [InlineData(AccountPaths.Invites, true)]
    [InlineData(RecipePaths.Recipes, true)]
    public async Task FormPost_Returns415(string path, bool asAdmin)
    {
        var client = asAdmin ? _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail)) : _app.NewClient();

        var response = await client.PostAsync(path, LoginKit.FormBody(), Token);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Theory]
    [InlineData(AccountPaths.Me)]
    [InlineData(AccountPaths.People)]
    [InlineData(RecipePaths.Recipes)]
    public async Task SessionAnswers_AreNotStored(string path)
    {
        var client = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));

        var response = await client.GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore, $"Cache-Control: {response.Headers.CacheControl}");
    }

    [Fact]
    public async Task SignIn_AnswerIsNotStored_AndAllowsNoOtherSite()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);
        using var request = new HttpRequestMessage(HttpMethod.Post, AccountPaths.Verify)
        {
            Content = JsonContent.Create(new VerifyRequest(Mia, code, MailLanguage.En), RSipeJsonContext.Default.VerifyRequest),
        };
        request.Headers.Add("Origin", "https://evil.example");

        var response = await _app.NewClient().SendAsync(request, Token);

        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private Task<DateTime> LastUsedAsync() =>
        _app.WithDatabaseAsync(database => database.Sessions.Select(session => session.LastUsedAt).SingleAsync(Token));
}
