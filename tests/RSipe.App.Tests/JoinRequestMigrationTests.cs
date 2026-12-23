using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The join requests migrations only add: a table, a column with a default to the push subscriptions, and a nullable
/// column, so the release before them runs on the new schema (docs/migrations.md, rule 1).
/// </summary>
public sealed class JoinRequestMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_OnlyAdds_AndTheReleaseBeforeStillSavesASubscription()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddJoinRequests", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            Assert.Equal(["JoinRequests"], after.Keys.Except(before.Keys));
            Assert.Equal(["PushSubscriptions"], before.Keys.Where(table => before[table] != after[table]));
            Assert.Equal(before["PushSubscriptions"].Replace("|", ";JoinRequests:INTEGER:1:0:0|", StringComparison.Ordinal), after["PushSubscriptions"]);

            // An insert as the release before writes it: no JoinRequests column.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Sessions (Id, UserId, TokenHash, CreatedAt, LastUsedAt) VALUES (1, 7, 'hash', '2026-12-01', '2026-12-01')", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO PushSubscriptions (SessionId, Endpoint, P256dh, Auth, Minutes, Language, Invites) VALUES (1, 'https://fcm.googleapis.com/a', 'p', 'a', 1200, 'en', 0)", Token);
            return 0;
        });
    }

    [Fact]
    public async Task KnowsMigration_OnlyAddsANullableColumn()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddJoinRequestKnows", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            Assert.Equal(before.Keys.Order(), after.Keys.Order());
            Assert.Equal(["JoinRequests"], before.Keys.Where(table => before[table] != after[table]).Order());
            Assert.Equal(before["JoinRequests"].Replace("|", ";Knows:TEXT:0::0|", StringComparison.Ordinal), after["JoinRequests"]);
            return 0;
        });
    }
}
