using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.DAL;
using RSipe.Lib.Accounts;

namespace RSipe.App.Login;

/// <summary>
/// At each start, makes the role admin follow <c>Login:AdminEmail</c>: the member with that address gets
/// it, and every other member with an address loses it. Without a member of that address yet, the sign-in
/// gives the role. Members without an address stay as they are: they left, or are Development sign-in
/// users. An empty setting changes nothing and logs a warning.
/// </summary>
public sealed class AdminRoleSync(IServiceScopeFactory scopes, IOptions<LoginOptions> options, ILogger<AdminRoleSync> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.AdminEmail))
        {
            logger.LogWarning("Login:AdminEmail is empty, so no role changes. Set it, for example as Login__AdminEmail in /etc/rsipe-com/app.env.");
            return;
        }

        var email = EmailAddress.Normalize(options.Value.AdminEmail);
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
        var removed = await database.Users
            .Where(user => user.Role == UserRole.Admin && user.Email != null && user.Email != email)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.Role, UserRole.Member), cancellationToken);
        var added = await database.Users
            .Where(user => user.Role != UserRole.Admin && user.Email == email && user.LeftAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.Role, UserRole.Admin), cancellationToken);
        if (removed + added > 0)
        {
            logger.LogInformation("Admin role set by the admin setting: {Added} member(s) got it, {Removed} lost it", added, removed);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
