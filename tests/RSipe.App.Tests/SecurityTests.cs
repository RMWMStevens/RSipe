using Microsoft.AspNetCore.Mvc.Testing;
using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

public sealed class SecurityTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/", false)]
    [InlineData("/index.html", false)]
    [InlineData("/css/landing.css", false)]
    [InlineData("/does-not-exist", false)]
    [InlineData("/api/v1/health", true)]
    [InlineData("/api/does-not-exist", true)]
    public async Task Response_HasSecurityHeaders(string path, bool isApi)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        Assert.Equal(isApi ? SecurityHeadersMiddleware.ApiContentSecurityPolicy : SecurityHeadersMiddleware.PageContentSecurityPolicy, policy);
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.Equal(SecurityHeadersMiddleware.PermissionsPolicy, Assert.Single(response.Headers.GetValues("Permissions-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Opener-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));
        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task HttpsResponse_HasStrictTransportSecurity()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var response = await client.GetAsync(new Uri("/", UriKind.Relative), Token);

        Assert.Equal(SecurityHeadersMiddleware.StrictTransportSecurity, Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));
    }

    // In production Apache calls the app over http from loopback and sends X-Forwarded-Proto.
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("203.0.113.5", false)]
    public async Task ForwardedHttps_HasStrictTransportSecurityOnlyFromLoopback(string remoteAddress, bool expected)
    {
        var context = await factory.Server.SendAsync(
            context =>
            {
                context.Request.Path = "/";
                context.Request.Headers["X-Forwarded-Proto"] = "https";
                context.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
            },
            Token);

        Assert.Equal(expected, context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    [Fact]
    public async Task ApiNotFound_ReturnsProblemDetails()
    {
        var response = await factory.CreateClient().GetAsync(new Uri("/api/does-not-exist", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PageNotFound_ReturnsBareStatusCode()
    {
        var response = await factory.CreateClient().GetAsync(new Uri("/does-not-exist", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Theory]
    [InlineData("rsipe.com", HttpStatusCode.OK)]
    [InlineData("www.rsipe.com", HttpStatusCode.OK)]
    [InlineData("127.0.0.1:5082", HttpStatusCode.OK)]
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    [InlineData("localhost", HttpStatusCode.BadRequest)]
    public async Task Production_OnlyAcceptsKnownHosts(string host, HttpStatusCode expected)
    {
        await using var production = new AppFactory { EnvironmentName = "Production" };
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Host = host;

        var response = await production.CreateClient().SendAsync(request, Token);

        Assert.Equal(expected, response.StatusCode);
    }
}
