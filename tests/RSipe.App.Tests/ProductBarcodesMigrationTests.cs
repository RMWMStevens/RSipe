using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The product barcodes migration only adds: a nullable column on the recipes, a flag with a default on the photos and a new table, so the
/// release before it runs on the new schema (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class ProductBarcodesMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheColumnsAndTheTable_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddProductBarcodes", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            Assert.DoesNotContain("SourceBarcode", await ColumnsAsync(database, "Recipes"));

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Rice', 'rice', 1, 4, 0, 0, 2, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO RecipePhotos (RecipeId, Kind, FileName, Width, Height, Bytes, SmallWidth, SmallHeight, SmallBytes, CreatedAt) " +
                "VALUES (3, 1, 'abcdefghijklmnopqrstuv', 400, 300, 1000, 200, 150, 500, '2026-12-01')", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Contains("SourceBarcode", await ColumnsAsync(database, "Recipes"));
            Assert.Contains("FromOpenFoodFacts", await ColumnsAsync(database, "RecipePhotos"));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Rice' AND SourceBarcode IS NULL").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM RecipePhotos WHERE RecipeId = 3 AND FromOpenFoodFacts = 0").SingleAsync(Token));
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM ProductTimes").SingleAsync(Token));
            return 0;
        });
    }

    private static async Task<List<string>> ColumnsAsync(DbContext database, string table) => table switch
    {
        "Recipes" => await database.Database.SqlQueryRaw<string>("SELECT name AS \"Value\" FROM pragma_table_info('Recipes')").ToListAsync(Token),
        _ => await database.Database.SqlQueryRaw<string>("SELECT name AS \"Value\" FROM pragma_table_info('RecipePhotos')").ToListAsync(Token),
    };
}
