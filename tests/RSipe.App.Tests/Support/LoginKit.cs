using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;
using RSipe.App.Login;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests.Support;

/// <summary>The steps the login tests share: ask for a code, sign in, call with a session.</summary>
public static class LoginKit
{
    private static int _nextClient;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Returns a client without cookies, calling from a client address of its own.</summary>
    public static HttpClient NewClient(this AppFactory factory, string? clientAddress = null)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add(TestClientAddress.Header, clientAddress ?? $"203.0.113.{Interlocked.Increment(ref _nextClient) % 250 + 1}");
        return client;
    }

    /// <summary>Returns a client that sends the session token in the cookie.</summary>
    public static HttpClient ClientWithSession(this AppFactory factory, string token)
    {
        var client = factory.NewClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{Sessions.CookieName}={token}");
        return client;
    }

    public static Task<HttpResponseMessage> AskCodeAsync(
        this HttpClient client, string email, MailLanguage language = MailLanguage.En, string? failedRequestId = null) =>
        client.PostAsync(AccountPaths.Code, JsonContent.Create(new CodeRequest(email, language, failedRequestId), RSipeJsonContext.Default.CodeRequest), Token);

    /// <summary>Returns the request id in the 202 answer to a code request.</summary>
    public static async Task<string> RequestIdOfAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CodeAccepted, Token))!.Id;
    }

    /// <summary>Asks whether the mail of a code request failed. Public: no session needed.</summary>
    public static async Task<bool> CodeMailFailedAsync(this HttpClient client, string requestId)
    {
        var response = await client.GetAsync(AccountPaths.CodeStatus(requestId), Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CodeMailAnswer, Token))!.Failed;
    }

    /// <summary>Waits until the mail of a request is marked failed, which the background runner does, and throws after a few seconds.</summary>
    public static async Task WaitForFailedMailAsync(this HttpClient client, string requestId)
    {
        var limit = TimeSpan.FromSeconds(10);
        var deadline = DateTime.UtcNow + limit;
        while (DateTime.UtcNow < deadline)
        {
            if (await client.CodeMailFailedAsync(requestId))
                return;
            await Task.Delay(20, Token);
        }

        throw new TimeoutException($"The mail of request {requestId} was not marked failed within {limit.TotalSeconds} s.");
    }

    public static Task<HttpResponseMessage> VerifyAsync(this HttpClient client, string email, string code, MailLanguage language = MailLanguage.En) =>
        client.PostAsync(AccountPaths.Verify, JsonContent.Create(new VerifyRequest(email, code, language), RSipeJsonContext.Default.VerifyRequest), Token);

    /// <summary>Asks for a code and returns the code from the mail (the <paramref name="mailNumber"/>th to that address).</summary>
    public static async Task<string> AskAndReadCodeAsync(this AppFactory factory, string email, int mailNumber = 1, HttpClient? client = null)
    {
        var response = await (client ?? factory.NewClient()).AskCodeAsync(email);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return FakeMailSender.CodeIn(await factory.Mail.WaitForAsync(email, mailNumber));
    }

    /// <summary>Signs in through the code mail and returns the session token.</summary>
    public static async Task<string> SignInAsync(this AppFactory factory, string email, int mailNumber = 1)
    {
        var code = await factory.AskAndReadCodeAsync(email, mailNumber);
        var response = await factory.NewClient().VerifyAsync(email, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return SessionTokenIn(response);
    }

    /// <summary>Returns the session token the answer sets in its cookie.</summary>
    public static string SessionTokenIn(HttpResponseMessage response)
    {
        var cookie = SetCookieHeaderValue.ParseList(response.Headers.GetValues(HeaderNames.SetCookie).ToList())
            .Single(value => value.Name == Sessions.CookieName);
        return cookie.Value.ToString();
    }

    /// <summary>Adds a member straight to the database and returns its id.</summary>
    public static Task<int> AddMemberAsync(this AppFactory factory, string name, string email, UserRole role = UserRole.Member) =>
        factory.WithDatabaseAsync(async database =>
        {
            var user = new User { DisplayName = name, Email = email, Role = role, CreatedAt = DateTime.UtcNow };
            database.Users.Add(user);
            await database.SaveChangesAsync(Token);
            return user.Id;
        });

    public static StringContent FormBody() => new("email=mia%40example.com", Encoding.UTF8, "application/x-www-form-urlencoded");
}
