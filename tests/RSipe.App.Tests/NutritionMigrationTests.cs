using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The nutrition migration only adds two columns that may be empty and a table, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1). Its seed leaves the admin's work alone (rule 5).
/// </summary>
public sealed class NutritionMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTwoEmptyColumnsAndATable_AndKeepsTheIngredientsOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddNutrition", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            Assert.DoesNotContain("NevoCode:INTEGER:0", await ColumnsAsync(database, "Ingredients"));
            Assert.Empty(await ColumnsAsync(database, "NevoFoods"));
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (Id, NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple) VALUES (9001, 'Lovage', 'lovage', 0, 0, 0)", Token);

            await migrator.MigrateAsync(target, Token);

            var columns = await ColumnsAsync(database, "Ingredients");
            Assert.Contains("NevoCode:INTEGER:0", columns);
            Assert.Contains("GramsPerPiece:TEXT:0", columns);
            Assert.NotEmpty(await ColumnsAsync(database, "NevoFoods"));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE Id = 9001 AND NameEn = 'Lovage' AND NevoCode IS NULL AND GramsPerPiece IS NULL").SingleAsync(Token));
            return 0;
        });
    }

    [Fact]
    public async Task Migration_LeavesAnIngredientTheAdminEditedAndARemovedName_AsTheyAre()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddNutrition", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET EditedByAdminAt = '2026-12-18 10:00:00' WHERE NameEnNormalized = 'onion'", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameEnNormalized, RemovedAt) VALUES (9999, 'carrot', '2026-12-18 10:00:00')", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Equal(0, await TouchedAsync(database, "onion"));
            Assert.Equal(0, await TouchedAsync(database, "carrot"));
            Assert.Equal(1, await TouchedAsync(database, "apple"));
            return 0;
        });
    }

    [Fact]
    public async Task FixMigration_ChangesTheLinksAndWeights_AndClearsTheLeftOutOnes_ButNotTheAdminsWork()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations.Single(name => name.EndsWith("_AddNutrition", StringComparison.Ordinal)), Token);
            Assert.Equal((1213, 1432, 63, 5238, 180m), await StateAsync(database));
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET EditedByAdminAt = '2026-12-18 10:00:00' WHERE NameEnNormalized = 'bacon lardons'", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameEnNormalized, RemovedAt) VALUES (9999, 'puff pastry', '2026-12-18 10:00:00')", Token);

            await migrator.MigrateAsync(migrations.Single(name => name.EndsWith("_FixNevoLinks", StringComparison.Ordinal)), Token);

            // Soy sauce and orange change; bacon lardons (edited) and puff pastry (a removed name) stay; red onion changes.
            Assert.Equal((5470, 1432, 5459, 5238, 140m), await StateAsync(database));
            return 0;
        });
    }

    [Fact]
    public async Task FixMigration_ClearsTheLinkOfALeftOutIngredient()
    {
        await _factory.MigrateDatabaseAsync(Token);

        await _factory.WithDatabaseAsync(async database =>
        {
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE NameEnNormalized IN ('puff pastry', 'vegan puff pastry') AND NevoCode IS NOT NULL").SingleAsync(Token));
            return 0;
        });
    }

    // The link of soy sauce, bacon lardons, red onion and puff pastry, and the grams of an orange.
    private static async Task<(int, int, int, int, decimal)> StateAsync(DbContext database)
    {
        var codes = await database.Database.SqlQuery<int>(
            $"SELECT NevoCode AS \"Value\" FROM Ingredients WHERE NameEnNormalized IN ('soy sauce', 'bacon lardons', 'red onion', 'puff pastry') ORDER BY CASE NameEnNormalized WHEN 'soy sauce' THEN 1 WHEN 'bacon lardons' THEN 2 WHEN 'red onion' THEN 3 ELSE 4 END").ToListAsync(Token);
        var orange = await database.Database.SqlQuery<string>($"SELECT GramsPerPiece AS \"Value\" FROM Ingredients WHERE NameEnNormalized = 'orange'").SingleAsync(Token);
        return (codes[0], codes[1], codes[2], codes[3], decimal.Parse(orange, System.Globalization.CultureInfo.InvariantCulture));
    }

    // The ingredients named here that have a link or a weight.
    private static async Task<int> TouchedAsync(DbContext database, string nameEn) =>
        await database.Database.SqlQuery<int>($"SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE NameEnNormalized = {nameEn} AND (NevoCode IS NOT NULL OR GramsPerPiece IS NOT NULL)").SingleAsync(Token);

    // The columns of a table as name:type:notnull.
    private static async Task<List<string>> ColumnsAsync(DbContext database, string table) =>
        await database.Database.SqlQuery<string>($"SELECT name || ':' || type || ':' || \"notnull\" AS \"Value\" FROM pragma_table_info({table})").ToListAsync(Token);
}
