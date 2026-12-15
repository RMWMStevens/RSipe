using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The group food rules migration only adds a table and two empty columns, so the release before it runs on the
/// new schema (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class GroupFoodRulesMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheGroupRulesTable_AndTwoNullColumns_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddGroupFoodRules", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await TablesAsync(database);
            Assert.DoesNotContain("GroupFoodRules", before.Keys);

            // A database with a member, a group the member is in, and a food rule.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage, Diet) VALUES (7, 'Mia', 0, 0, 2)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Groups (Id, Name, CreatedAt) VALUES (3, 'Home', '2026-12-01')", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO GroupMembers (GroupId, UserId, AddedAt) VALUES (3, 7, '2026-12-01')", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO FoodRules (UserId, Kind, Allergen) VALUES (7, 3, 64)", Token);

            await migrator.MigrateAsync(target, Token);
            var after = await TablesAsync(database);

            // Every table is as it was, except the two that got a column; the new table is empty.
            foreach (var (table, columns) in before.Where(pair => pair.Key is not ("__EFMigrationsHistory" or "Users" or "Groups")))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(before["Users"] + ";DefaultGroupId:INTEGER:0", after["Users"]);
            Assert.Equal(before["Groups"] + ";Diet:INTEGER:0", after["Groups"]);
            Assert.Equal(["GroupFoodRules"], after.Keys.Except(before.Keys));
            Assert.Equal(0, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM GroupFoodRules"));

            // The rows are there, with the new columns empty.
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM Users WHERE Id = 7 AND Diet = 2 AND DefaultGroupId IS NULL"));
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM Groups WHERE Id = 3 AND Name = 'Home' AND Diet IS NULL"));
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM GroupMembers WHERE GroupId = 3 AND UserId = 7"));
            Assert.Equal(1, await CountAsync(database, "SELECT COUNT(*) AS \"Value\" FROM FoodRules WHERE UserId = 7 AND Allergen = 64"));
            return 0;
        });
    }

    private static Task<int> CountAsync(DbContext database, string sql) => database.Database.SqlQueryRaw<int>(sql).SingleAsync(Token);

    // Each table with its columns: name, type and "not null".
    private static async Task<Dictionary<string, string>> TablesAsync(DbContext database)
    {
        var connection = database.Database.GetDbConnection();
        await connection.OpenAsync(Token);
        try
        {
            var tables = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT m.name, (SELECT group_concat(c.name || ':' || c.type || ':' || c."notnull", ';') FROM pragma_table_info(m.name) c)
                FROM sqlite_master m
                WHERE m.type = 'table' AND m.name NOT LIKE 'sqlite_%'
                """;
            await using var reader = await command.ExecuteReaderAsync(Token);
            while (await reader.ReadAsync(Token))
            {
                tables[reader.GetString(0)] = reader.GetString(1);
            }

            return tables;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }
}
