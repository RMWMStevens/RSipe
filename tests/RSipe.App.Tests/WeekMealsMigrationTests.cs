using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The week meals migration only adds two tables, so the release before it runs on the new schema (docs/migrations.md,
/// rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class WeekMealsMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheTwoTables_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddWeekMeals", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            Assert.Empty(await TablesAsync(database));

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Equal(["PlannedMealFrozen", "PlannedMeals"], await TablesAsync(database));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Soup'").SingleAsync(Token));
            return 0;
        });
    }

    [Fact]
    public async Task PlannedMeals_ABothPlansOrNeitherRow_IsRefusedByTheDatabase()
    {
        await _factory.MigrateDatabaseAsync(Token);
        await _factory.WithDatabaseAsync(async database =>
        {
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Groups (Id, Name, CreatedAt) VALUES (1, 'Home', '2026-12-01')", Token);

            const string Columns = "INSERT INTO PlannedMeals (GroupId, OwnerId, RecipeId, Day, Days, People, Servings, CreatedAt) VALUES ";
            await Assert.ThrowsAnyAsync<Exception>(() => database.Database.ExecuteSqlRawAsync(Columns + "(1, 7, 3, '2026-12-08', 1, 2, '2', '2026-12-01')", Token));
            await Assert.ThrowsAnyAsync<Exception>(() => database.Database.ExecuteSqlRawAsync(Columns + "(NULL, NULL, 3, '2026-12-08', 1, 2, '2', '2026-12-01')", Token));
            Assert.Equal(1, await database.Database.ExecuteSqlRawAsync(Columns + "(1, NULL, 3, '2026-12-08', 1, 2, '2', '2026-12-01')", Token));
            return 0;
        });
    }

    // The week plan tables, by name.
    private static async Task<List<string>> TablesAsync(DbContext database) =>
        await database.Database.SqlQueryRaw<string>("SELECT name AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name LIKE 'PlannedMeal%' ORDER BY name").ToListAsync(Token);
}
