using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The adds migration only adds one table, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class RecipeAddMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheRecipeAddsTable_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddRecipeAdds", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await TablesAsync(database);
            Assert.DoesNotContain("RecipeAdds", before.Keys);

            // A database with a member, a recipe and a pin.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RecipePins (RecipeId, UserId, PinnedAt) VALUES (3, 7, '2026-12-02')", Token);

            await migrator.MigrateAsync(target, Token);
            var after = await TablesAsync(database);

            // Every table is as it was, and the new one is empty.
            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(["RecipeAdds"], after.Keys.Except(before.Keys));
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM RecipeAdds").SingleAsync(Token));

            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Users WHERE Id = 7 AND DisplayName = 'Mia'").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Soup'").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM RecipePins WHERE RecipeId = 3 AND UserId = 7").SingleAsync(Token));
            return 0;
        });
    }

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
