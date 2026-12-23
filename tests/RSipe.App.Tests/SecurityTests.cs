using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.DAL;

namespace RSipe.App.Tests;

public sealed class SecurityTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/", SecurityHeadersMiddleware.LandingContentSecurityPolicy)]
    [InlineData("/index.html", SecurityHeadersMiddleware.LandingContentSecurityPolicy)]
    [InlineData("/index.nl.html", SecurityHeadersMiddleware.LandingContentSecurityPolicy)]
    [InlineData("/css/landing.css", SecurityHeadersMiddleware.PageContentSecurityPolicy)]
    [InlineData("/js/landing.js", SecurityHeadersMiddleware.PageContentSecurityPolicy)]
    [InlineData("/does-not-exist", SecurityHeadersMiddleware.PageContentSecurityPolicy)]
    [InlineData("/apple", SecurityHeadersMiddleware.PageContentSecurityPolicy)]
    [InlineData("/api/v1/health", SecurityHeadersMiddleware.ApiContentSecurityPolicy)]
    [InlineData("/api/does-not-exist", SecurityHeadersMiddleware.ApiContentSecurityPolicy)]
    [InlineData("/app/", SecurityHeadersMiddleware.AppContentSecurityPolicy)]
    [InlineData("/app/start-times", SecurityHeadersMiddleware.AppContentSecurityPolicy)]
    [InlineData("/app/js/app.js", SecurityHeadersMiddleware.AppContentSecurityPolicy)]
    public async Task Response_HasSecurityHeaders(string path, string contentSecurityPolicy)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(contentSecurityPolicy, Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(response.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        // Only the app asks for the camera, to scan a barcode: every other path keeps it off.
        var permissions = path.StartsWith("/app/", StringComparison.Ordinal) ? SecurityHeadersMiddleware.AppPermissionsPolicy : SecurityHeadersMiddleware.PermissionsPolicy;
        Assert.Equal(permissions, Assert.Single(response.Headers.GetValues("Permissions-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Opener-Policy")));
        Assert.Equal("same-origin", Assert.Single(response.Headers.GetValues("Cross-Origin-Resource-Policy")));
        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
    }

    // A crash outside /api: the handler keeps the headers on the empty 500.
    [Fact]
    public async Task Response_ToACrashOfAPage_IsAnEmpty500WithTheSecurityHeaders()
    {
        await using var app = new AppFactory();
        using var crashing = app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<RSipeDbContext>(_ => throw new InvalidOperationException("Synthetic test failure"))));

        var response = await crashing.CreateClient().GetAsync(new Uri("/r/abcdefghijklmnopqrstuv", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync(Token));
        Assert.Equal(SecurityHeadersMiddleware.PageContentSecurityPolicy, Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }

    [Theory]
    [InlineData("/app/", "camera=(self)")]
    [InlineData("/app/scan", "camera=(self)")]
    [InlineData("/", "camera=()")]
    [InlineData("/api/v1/health", "camera=()")]
    [InlineData("/application", "camera=()")]
    [InlineData("/scanner/es/reader/index.js", "camera=()")]
    public async Task Response_AllowsTheCameraOnlyOnTheApp(string path, string camera)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        var policy = Assert.Single(response.Headers.GetValues("Permissions-Policy"));
        Assert.Contains(camera, policy, StringComparison.Ordinal);
        Assert.Equal(camera == "camera=(self)" ? 1 : 0, policy.Split(", ").Count(part => part == "camera=(self)"));
        Assert.DoesNotContain("microphone=(self)", policy, StringComparison.Ordinal);
    }

    // The install page may run its own script, register the app's worker and link the app's
    // manifest, all from the site. Nothing inline.
    [Fact]
    public void PagePolicy_AllowsOnlyFilesFromTheSite()
    {
        Assert.Equal(
            "default-src 'none'; script-src 'self'; worker-src 'self'; manifest-src 'self'; style-src 'self'; " +
            "img-src 'self'; font-src 'self'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'",
            SecurityHeadersMiddleware.PageContentSecurityPolicy);
        // The landing page alone also sends its form to the site.
        Assert.Equal(SecurityHeadersMiddleware.PageContentSecurityPolicy + "; connect-src 'self'", SecurityHeadersMiddleware.LandingContentSecurityPolicy);
    }

    // The editor shows a picked photo from a blob: address before it is uploaded; nothing else in the policies allows blob:.
    [Fact]
    public void AppPolicy_AllowsBlobImages_AndNoPolicyAllowsMoreThanThat()
    {
        Assert.Equal(
            "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; style-src 'self'; img-src 'self' blob:; " +
            "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'",
            SecurityHeadersMiddleware.AppContentSecurityPolicy);
        Assert.DoesNotContain("blob:", SecurityHeadersMiddleware.PageContentSecurityPolicy, StringComparison.Ordinal);
        Assert.DoesNotContain("blob:", SecurityHeadersMiddleware.ApiContentSecurityPolicy, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HttpsResponse_HasStrictTransportSecurity()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        var response = await client.GetAsync(new Uri("/", UriKind.Relative), Token);

        Assert.Equal(SecurityHeadersMiddleware.StrictTransportSecurity, Assert.Single(response.Headers.GetValues("Strict-Transport-Security")));
    }

    // In production Apache calls the app over http through a socket file, whose connection has no
    // address, and sends X-Forwarded-Proto.
    [Theory]
    [InlineData(null, true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("203.0.113.5", false)]
    public async Task ForwardedHttps_HasStrictTransportSecurityOnlyFromTheSocketOrLoopback(string? remoteAddress, bool expected)
    {
        var context = await factory.Server.SendAsync(
            context =>
            {
                context.Request.Path = "/";
                context.Request.Headers["X-Forwarded-Proto"] = "https";
                context.Connection.RemoteIpAddress = remoteAddress is null ? null : IPAddress.Parse(remoteAddress);
            },
            Token);

        Assert.Equal(expected, context.Response.Headers.ContainsKey("Strict-Transport-Security"));
    }

    // The limits per visitor count by the address Apache adds to X-Forwarded-For.
    [Fact]
    public async Task ForwardedClient_OverTheSocket_IsTheAddressApacheSends()
    {
        var context = await factory.Server.SendAsync(
            context =>
            {
                context.Request.Path = "/";
                context.Request.Headers["X-Forwarded-For"] = "203.0.113.5";
                context.Connection.RemoteIpAddress = null;
            },
            Token);

        Assert.Equal("203.0.113.5", RequestInfo.ClientKey(context));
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
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    [InlineData("localhost", HttpStatusCode.BadRequest)]
    public async Task Production_OnlyAcceptsKnownHosts(string host, HttpStatusCode expected)
    {
        await using var production = new AppFactory { EnvironmentName = "Production", Settings = AppFactory.ProductionMailSettings };
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Host = host;

        var response = await production.CreateClient().SendAsync(request, Token);

        Assert.Equal(expected, response.StatusCode);
    }
}
