using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The group consent migration adds two columns, so the release before it runs on the new schema (docs/migrations.md,
/// rule 1). Groups that exist keep their earliest member accepted and the rest are invited; every member shares their
/// food rules.
/// </summary>
public sealed class GroupConsentMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_KeepsTheEarliestMemberOfEachGroup_AndInvitesTheRest()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddGroupConsent", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            // Members 1 to 6. Group 3 "Home": member 1 made it, 2 and 3 were added later. Group 4 "Club": its creator left, so
            // member 5 is the earliest row, and 6 came after. Members 2 and 6 had picked their group as the default.
            for (var id = 1; id <= 6; id++)
            {
                await Sql(database, $"INSERT INTO Users (Id, DisplayName, Role, MailLanguage, DefaultGroupId) VALUES ({id}, 'Member {id}', 0, 0, {(id == 2 ? "3" : id == 6 ? "4" : "NULL")})");
            }
            await Sql(database, "INSERT INTO Groups (Id, Name, CreatedAt) VALUES (3, 'Home', '2026-12-01'), (4, 'Club', '2026-12-01')");
            await Sql(database, "INSERT INTO GroupMembers (GroupId, UserId, AddedAt) VALUES (3, 1, '2026-12-01 10:00:00'), (3, 2, '2026-12-02 10:00:00'), (3, 3, '2026-12-03 10:00:00')");
            await Sql(database, "INSERT INTO GroupMembers (GroupId, UserId, AddedAt) VALUES (4, 6, '2026-12-05 10:00:00'), (4, 5, '2026-12-04 10:00:00')");

            await migrator.MigrateAsync(target, Token);

            Assert.Equal([1, 5], await IdsAsync(database, "SELECT UserId AS \"Value\" FROM GroupMembers WHERE AcceptedAt IS NOT NULL ORDER BY UserId"));
            Assert.Equal([2, 3, 6], await IdsAsync(database, "SELECT UserId AS \"Value\" FROM GroupMembers WHERE AcceptedAt IS NULL ORDER BY UserId"));
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM GroupMembers WHERE UserId = 1 AND AcceptedAt = AddedAt"));

            // Everyone shares; a default group the member never accepted is gone, one they accepted stays.
            Assert.Equal(6, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM Users WHERE ShareFoodRules = 1"));
            Assert.Equal(0, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM Users WHERE DefaultGroupId IS NOT NULL"));
            return 0;
        });
    }

    [Fact]
    public async Task Migration_KeepsADefaultGroupTheMemberAccepted()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddGroupConsent", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            await Sql(database, "INSERT INTO Users (Id, DisplayName, Role, MailLanguage, DefaultGroupId) VALUES (1, 'Mia', 0, 0, 3)");
            await Sql(database, "INSERT INTO Groups (Id, Name, CreatedAt) VALUES (3, 'Home', '2026-12-01')");
            await Sql(database, "INSERT INTO GroupMembers (GroupId, UserId, AddedAt) VALUES (3, 1, '2026-12-01 10:00:00')");

            await migrator.MigrateAsync(target, Token);

            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM Users WHERE Id = 1 AND DefaultGroupId = 3"));
            return 0;
        });
    }

    private static Task<int> Sql(DbContext database, string sql) => database.Database.ExecuteSqlRawAsync(sql, Token);

    private static Task<int> CountAsync(DbContext database, string sql) => database.Database.SqlQueryRaw<int>(sql).SingleAsync(Token);

    private static Task<List<int>> IdsAsync(DbContext database, string sql) => database.Database.SqlQueryRaw<int>(sql).ToListAsync(Token);
}
