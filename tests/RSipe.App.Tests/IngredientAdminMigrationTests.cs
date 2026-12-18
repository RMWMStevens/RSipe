using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The admin-ingredients migration only adds a column that may be empty and two tables, so the release before it runs on the
/// new schema (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class IngredientAdminMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsAnEmptyColumnAndTwoTables_AndKeepsTheIngredientsOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddIngredientAdmin", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            Assert.DoesNotContain("EditedByAdminAt:TEXT:0", await ColumnsAsync(database, "Ingredients"));
            Assert.Empty(await ColumnsAsync(database, "RemovedIngredients"));

            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (Id, NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple) VALUES (9001, 'Lovage', 'lovage', 0, 0, 0)", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Contains("EditedByAdminAt:TEXT:0", await ColumnsAsync(database, "Ingredients"));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Ingredients WHERE Id = 9001 AND NameEn = 'Lovage' AND EditedByAdminAt IS NULL").SingleAsync(Token));
            Assert.NotEmpty(await ColumnsAsync(database, "RemovedIngredients"));
            Assert.NotEmpty(await ColumnsAsync(database, "IngredientReplacements"));
            return 0;
        });
    }

    // The columns of a table as name:type:notnull.
    private static async Task<List<string>> ColumnsAsync(DbContext database, string table) =>
        await database.Database.SqlQuery<string>($"SELECT name || ':' || type || ':' || \"notnull\" AS \"Value\" FROM pragma_table_info({table})").ToListAsync(Token);
}
