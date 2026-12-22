using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Seed;

namespace RSipe.App.Tests;

/// <summary>
/// The days-fresh migration changes no schema (the column exists since AddRecipes) and no data but the
/// DaysFresh column, so the release before it runs on the same schema (docs/migrations.md, rule 1).
/// </summary>
public sealed class DaysFreshMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_ChangesNoSchemaAndOnlyTheDaysFreshColumn()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddDaysFresh", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var schemaBefore = await MigrationSchema.SchemaAsync(database);
            var dataBefore = await DumpIngredientsAsync(database);

            await migrator.MigrateAsync(target, Token);
            var schemaAfter = await MigrationSchema.SchemaAsync(database);
            var dataAfter = await DumpIngredientsAsync(database);

            Assert.Equal(schemaBefore, schemaAfter);
            Assert.Equal(dataBefore.Count, dataAfter.Count);

            var expected = DaysFreshSeed.Read(DaysFreshSeed.First).ToDictionary(row => row.NameEnNormalized, row => row.Days);
            for (var index = 0; index < dataBefore.Count; index++)
            {
                foreach (var (column, value) in dataBefore[index])
                {
                    if (column != "DaysFresh")
                    {
                        Assert.Equal(value, dataAfter[index][column]);
                    }
                }

                Assert.Null(dataBefore[index]["DaysFresh"]);
                var name = (string)dataAfter[index]["NameEnNormalized"]!;
                int? wanted = expected.TryGetValue(name, out var days) ? days : null;
                int? actual = dataAfter[index]["DaysFresh"] is long stored ? (int?)stored : null;
                Assert.Equal(wanted, actual);
            }

            return 0;
        });
    }

    [Fact]
    public async Task Migration_FillsARowTheAdminEditedToo()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddDaysFresh", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var row = DaysFreshSeed.Read(DaysFreshSeed.First).Single(row => row.NameEnNormalized == "apple");
            Assert.Equal(1, await database.Database.ExecuteSqlAsync(
                $"UPDATE Ingredients SET EditedByAdminAt = '2026-12-01 00:00:00' WHERE NameEnNormalized = {row.NameEnNormalized}", Token));

            await migrator.MigrateAsync(target, Token);

            var apple = (await DumpIngredientsAsync(database)).Single(ingredient => (string?)ingredient["NameEnNormalized"] == row.NameEnNormalized);
            Assert.Equal((long)row.Days, apple["DaysFresh"]);
            return 0;
        });
    }

    // Every column of every ingredient row, so the comparison above sees a change in any column but DaysFresh.
    private static async Task<List<Dictionary<string, object?>>> DumpIngredientsAsync(RSipeDbContext database)
    {
        var connection = database.Database.GetDbConnection();
        await connection.OpenAsync(Token);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM Ingredients ORDER BY Id";
            await using var reader = await command.ExecuteReaderAsync(Token);
            var rows = new List<Dictionary<string, object?>>();
            while (await reader.ReadAsync(Token))
            {
                var row = new Dictionary<string, object?>(StringComparer.Ordinal);
                for (var index = 0; index < reader.FieldCount; index++)
                {
                    row[reader.GetName(index)] = await reader.IsDBNullAsync(index, Token) ? null : reader.GetValue(index);
                }

                rows.Add(row);
            }

            return rows;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }
}
