using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The notes migration only adds one table, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class RecipeNoteMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheRecipeNotesTable_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddRecipeNotes", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);
            Assert.DoesNotContain("RecipeNotes", before.Keys);

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            // Every table is as it was, and the new one is empty.
            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(["RecipeNotes"], after.Keys.Except(before.Keys));
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM RecipeNotes").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Soup'").SingleAsync(Token));

            // The release before knows nothing of the table: it deletes a recipe as it did, and the note goes with it.
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO RecipeNotes (RecipeId, UserId, Text, ForGroups, UpdatedAt) VALUES (3, 7, 'less salt', 0, '2026-12-02')", Token);
            await database.Database.ExecuteSqlRawAsync("DELETE FROM Recipes WHERE Id = 3", Token);
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM RecipeNotes").SingleAsync(Token));
            return 0;
        });
    }
}
