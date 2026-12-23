using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.Tests;

// Login:Enabled is off unless set, and off means no login at all. Production sets it. Also: the migrations match the model.
public sealed class LoginSwitchTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("POST", AccountPaths.Code)]
    [InlineData("GET", AccountPaths.Code + "/some-request-id")]
    [InlineData("POST", AccountPaths.Verify)]
    [InlineData("POST", AccountPaths.SignOut)]
    [InlineData("POST", AccountPaths.SignOutEverywhere)]
    [InlineData("GET", AccountPaths.Me)]
    [InlineData("DELETE", AccountPaths.Me)]
    [InlineData("GET", AccountPaths.People)]
    [InlineData("POST", AccountPaths.Invites)]
    [InlineData("POST", AccountPaths.JoinRequests)]
    [InlineData("DELETE", AccountPaths.People + "/requests/1")]
    public async Task LoginOff_LoginEndpointsDoNotExist(string method, string path)
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { email = "mia@example.com" });
        }

        var response = await app.CreateClientFor("Test cook").SendAsync(request, Token);

        // A path without an endpoint: 404, or 405 for a method other than GET, because the static
        // files' catch-all route takes only GET and HEAD.
        Assert.Equal(method == "GET" ? HttpStatusCode.NotFound : HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task LoginOff_AppLearnsItFromMe_404()
    {
        await using var app = new AppFactory();

        var response = await app.CreateClient().GetAsync(AccountPaths.Me, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task LoginOff_RegistersNoMailSender()
    {
        await using var app = new AppFactory();

        Assert.Null(app.Services.GetService<IMailSender>());
    }

    // The real appsettings.json and appsettings.Production.json, as the server loads them: they switch
    // the login on, so without the mail settings of app.env the app stops at start.
    [Fact]
    public async Task Production_RealSettingsWithoutMailSettings_StopsAtStart()
    {
        await using var production = new AppFactory { EnvironmentName = "Production" };

        var error = Assert.Throws<InvalidOperationException>(() => production.CreateClient());

        Assert.Contains("Mail:Host", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_RealSettingsWithMailSettings_LoginEndpointsExist()
    {
        await using var production = new AppFactory { EnvironmentName = "Production", Settings = AppFactory.ProductionMailSettings };
        // Production only accepts its own host names, and 127.0.0.1 for Apache.
        var client = production.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("http://127.0.0.1") });

        var response = await client.GetAsync(AccountPaths.Me, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Production_LoginOnWithoutMailSettings_StopsAtStartAndNamesThem()
    {
        await using var production = new AppFactory
        {
            EnvironmentName = "Production",
            Settings = new Dictionary<string, string?> { ["Mail:Host"] = "smtp.example.com" },
        };

        var error = Assert.Throws<InvalidOperationException>(() => production.CreateClient());

        Assert.Contains("Mail:User", error.Message, StringComparison.Ordinal);
        Assert.Contains("Mail:Password", error.Message, StringComparison.Ordinal);
        Assert.Contains("Mail:From", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Mail:Host", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Production_LoginOnWithMailSettings_Starts()
    {
        await using var production = new AppFactory
        {
            EnvironmentName = "Production",
            Settings = AppFactory.ProductionMailSettings,
        };

        Assert.IsType<RSipe.Providers.Email.SmtpMailSender>(production.Services.GetRequiredService<IMailSender>());
    }

    [Fact]
    public async Task Testing_LoginOnWithoutMailHost_WritesMailsToTheLog()
    {
        await using var app = new AppFactory { Settings = new Dictionary<string, string?> { ["Login:Enabled"] = "true" } };

        Assert.IsType<DevelopmentMailSender>(app.Services.GetRequiredService<IMailSender>());
    }

    [Fact]
    public async Task Migrations_MatchTheModel()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);

        Assert.False(await app.WithDatabaseAsync(database => Task.FromResult(database.Database.HasPendingModelChanges())));
    }
}
