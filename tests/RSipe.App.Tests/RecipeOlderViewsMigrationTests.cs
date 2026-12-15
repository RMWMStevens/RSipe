using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The older-views migration only adds one column, with 0 for each recipe, so the release before it runs on the new
/// schema (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class RecipeOlderViewsMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheOlderViewsColumnWithZero_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddRecipeOlderViews", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            Assert.DoesNotContain("OlderViews", await ColumnsAsync(database));

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RecipeViews (RecipeId, UserId, Day, LastOpenedAt) VALUES (3, 7, '2026-12-01', '2026-12-01 10:00:00')", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Contains("OlderViews:INTEGER:1", await ColumnsAsync(database));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Id = 3 AND Name = 'Soup' AND Version = 1 AND OlderViews = 0").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM RecipeViews WHERE RecipeId = 3 AND UserId = 7").SingleAsync(Token));
            return 0;
        });
    }

    // The columns of Recipes as name:type:notnull.
    private static async Task<List<string>> ColumnsAsync(DbContext database) =>
        await database.Database.SqlQueryRaw<string>("SELECT name || ':' || type || ':' || \"notnull\" AS \"Value\" FROM pragma_table_info('Recipes')").ToListAsync(Token);
}
