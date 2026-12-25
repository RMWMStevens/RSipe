using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The cooked migration only adds one table and one user column with a default, so the release before it runs on the
/// new schema (docs/migrations.md, rule 1), and a database with data keeps all of it. Existing members get the
/// "Remember what I ate" switch on. The migration of the saved amount only adds a column with a default.
/// </summary>
public sealed class CookedMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task SavedCentsMigration_AddsOneColumn_AndTheReleaseBeforeStillSaves()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddCookedMealSavedCents", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO CookedMeals (RecipeId, UserId, Day) VALUES (3, 7, '2026-12-02')", Token);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            Assert.Equal(before.Keys.Order(StringComparer.Ordinal), after.Keys.Order(StringComparer.Ordinal));
            foreach (var (table, columns) in before.Where(pair => pair.Key is not ("__EFMigrationsHistory" or "CookedMeals")))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Contains("SavedCents:INTEGER:1:0:0", after["CookedMeals"], StringComparison.Ordinal);

            // The release before inserts without the column.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO CookedMeals (RecipeId, UserId, Day) VALUES (3, 7, '2026-12-03')", Token);
            Assert.Equal([0, 0], await database.Database.SqlQueryRaw<int>("SELECT SavedCents AS \"Value\" FROM CookedMeals").ToListAsync(Token));
            return 0;
        });
    }

    [Fact]
    public async Task Migration_AddsTheCookedMealsTableAndTheSwitch_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddCookedMeals", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);
            Assert.DoesNotContain("CookedMeals", before.Keys);
            Assert.DoesNotContain("RememberWhatIAte", before["Users"], StringComparison.Ordinal);

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            // Every table is as it was but for the Users column, and the new table is empty, with the unique index of
            // one row per member, recipe and day.
            foreach (var (table, columns) in before.Where(pair => pair.Key is not ("__EFMigrationsHistory" or "Users")))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(["CookedMeals"], after.Keys.Except(before.Keys));
            Assert.Contains("RememberWhatIAte:INTEGER:1:1:0", after["Users"], StringComparison.Ordinal);
            Assert.Equal(before["Users"].Replace("|", ";RememberWhatIAte:INTEGER:1:1:0|", StringComparison.Ordinal), after["Users"]);
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM CookedMeals").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'index' AND name = 'IX_CookedMeals_RecipeId_UserId_Day' AND sql LIKE '%UNIQUE%'").SingleAsync(Token));

            // Existing members and members the release before adds get the switch on, and keep their data.
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT RememberWhatIAte AS \"Value\" FROM Users WHERE Id = 7").SingleAsync(Token));
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (8, 'Rob', 0, 0)", Token);
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT RememberWhatIAte AS \"Value\" FROM Users WHERE Id = 8").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Soup'").SingleAsync(Token));

            // The release before knows nothing of the column or the table: it adds a recipe as it did, and deletes one
            // with its cooked rows.
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (4, 7, 'Stew', 'stew', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO CookedMeals (RecipeId, UserId, Day) VALUES (3, 7, '2026-12-02')", Token);
            await database.Database.ExecuteSqlRawAsync("DELETE FROM Recipes WHERE Id = 3", Token);
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM CookedMeals").SingleAsync(Token));
            return 0;
        });
    }
}
