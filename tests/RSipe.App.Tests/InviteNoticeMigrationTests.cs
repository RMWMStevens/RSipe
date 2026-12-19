using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.Lib.Push;

namespace RSipe.App.Tests;

/// <summary>
/// The invitation notices migration only adds a column to the push subscriptions, so the release before it runs on the
/// new schema (docs/migrations.md, rule 1). A device that has only invitation notices has a time that no release finds
/// due, so the release before sends it no freezer reminder.
/// </summary>
public sealed class InviteNoticeMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_OnlyAddsTheInvitesColumn_AndKeepsTheSubscriptionsOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddInviteNotices", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);

            await Sql(database, "INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)");
            await Sql(database, "INSERT INTO Sessions (Id, UserId, TokenHash, CreatedAt, LastUsedAt) VALUES (1, 7, 'hash', '2026-12-01', '2026-12-01')");
            await Sql(database, "INSERT INTO PushSubscriptions (SessionId, Endpoint, P256dh, Auth, Minutes, Language) VALUES (1, 'https://fcm.googleapis.com/a', 'p', 'a', 1200, 'en')");

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            Assert.Equal(before.Keys.Order(), after.Keys.Order());
            Assert.Equal(["PushSubscriptions"], before.Keys.Where(table => before[table] != after[table]));
            Assert.Equal(before["PushSubscriptions"].Replace("|", ";Invites:INTEGER:1:0:0|", StringComparison.Ordinal), after["PushSubscriptions"]);
            // The reminder that was there stays a reminder, with no invitation notices.
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM PushSubscriptions WHERE Minutes = 1200 AND Invites = 0"));
            return 0;
        });
    }

    [Fact]
    public async Task FreezerReminderOrchestrator_ReleaseBefore_StillSavesASubscription_AndNeverFindsAnInviteOnlyDeviceDue()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            await database.Database.MigrateAsync(Token);
            await Sql(database, "INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)");
            await Sql(database, "INSERT INTO Sessions (Id, UserId, TokenHash, CreatedAt, LastUsedAt) VALUES (1, 7, 'a', '2026-12-01', '2026-12-01'), (2, 7, 'b', '2026-12-01', '2026-12-01')");

            // An insert as the release before writes it: no Invites column.
            await Sql(database, "INSERT INTO PushSubscriptions (SessionId, Endpoint, P256dh, Auth, Minutes, Language) VALUES (1, 'https://fcm.googleapis.com/a', 'p', 'a', 1200, 'en')");
            // A device with only invitation notices, as this release writes it.
            await Sql(database, $"INSERT INTO PushSubscriptions (SessionId, Endpoint, P256dh, Auth, Minutes, Language, Invites) VALUES (2, 'https://fcm.googleapis.com/b', 'p', 'a', {PushRules.NoReminder}, 'en', 1)");

            // The release before finds a device due when its minute is at or before the minute of the day (at most 23:59).
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM PushSubscriptions WHERE Minutes <= 1439"));
            return 0;
        });
    }

    private static Task<int> Sql(DbContext database, string sql) => database.Database.ExecuteSqlRawAsync(sql, Token);

    private static Task<int> CountAsync(DbContext database, string sql) => database.Database.SqlQueryRaw<int>(sql).SingleAsync(Token);
}
