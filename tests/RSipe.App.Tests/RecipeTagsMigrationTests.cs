using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The style and spice migration only adds: two columns on the recipes with a default, so the release before it runs on
/// the new schema (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class RecipeTagsMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheColumns_KeepsARecipe_AndTheReleaseBeforeStillWritesOne()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddRecipeStyleAndSpice", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            // What the release before writes: no style or spice column.
            const string Insert =
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES ({0}, 7, 'Rice', 'rice', 1, 4, 0, 0, 2, '2026-12-01', '2026-12-01', 1)";
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(Insert, [3], Token);

            await migrator.MigrateAsync(target, Token);
            await database.Database.ExecuteSqlRawAsync(Insert, [4], Token);

            Assert.Equal(2, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Recipes WHERE Name = 'Rice' AND Style = 0 AND Spice = 0").SingleAsync(Token));
            return 0;
        });
    }
}
