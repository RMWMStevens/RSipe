using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

/// <summary>At each start the role admin follows <c>Login:AdminEmail</c>.</summary>
public sealed class AdminRoleSyncTests : IAsyncLifetime
{
    private const string Ann = "ann@example.com";
    private const string Bo = "bo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Ann", Ann, UserRole.Admin);
        await _app.AddMemberAsync("Bo", Bo);
        // A Development sign-in user has no address; the setting says nothing about it.
        await _app.WithDatabaseAsync(async database =>
        {
            database.Users.Add(new User { DisplayName = "Dev", Role = UserRole.Admin, CreatedAt = DateTime.UtcNow });
            return await database.SaveChangesAsync(Token);
        });
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // Starts the app again on the same database, with another admin address.
    private void StartWith(string adminEmail) =>
        _ = _app.WithWebHostBuilder(builder => builder.UseSetting("Login:AdminEmail", adminEmail)).Services;

    private Task<Dictionary<string, UserRole>> RolesAsync() =>
        _app.WithDatabaseAsync(database => database.Users.AsNoTracking().ToDictionaryAsync(user => user.DisplayName, user => user.Role, Token));

    [Fact]
    public async Task Start_WithAnotherAdminAddress_MovesTheRole()
    {
        StartWith("  BO@example.com ");

        var roles = await RolesAsync();
        Assert.Equal((UserRole.Member, UserRole.Admin, UserRole.Admin), (roles["Ann"], roles["Bo"], roles["Dev"]));
    }

    [Fact]
    public async Task Start_WithAnAddressOfNoMember_TakesTheRoleFromTheOthers()
    {
        StartWith("new@example.com");

        var roles = await RolesAsync();
        Assert.Equal((UserRole.Member, UserRole.Member), (roles["Ann"], roles["Bo"]));
    }

    [Fact]
    public async Task Start_WithoutAnAdminAddress_ChangesNothingAndWarns()
    {
        StartWith("");

        var roles = await RolesAsync();
        Assert.Equal((UserRole.Admin, UserRole.Member), (roles["Ann"], roles["Bo"]));
        Assert.Contains(_app.Logs.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("Login:AdminEmail is empty", StringComparison.Ordinal));
    }
}
