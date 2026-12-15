using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The variations migration only adds tables, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1).
/// </summary>
public sealed class VariationMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_ChangesNoExistingTableAndAddsTheVariationTables()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddVariations", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await SchemaAsync(database);
            Assert.DoesNotContain("Variations", before.Keys);

            await migrator.MigrateAsync(target, Token);
            var after = await SchemaAsync(database);

            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(
                ["VariationChanges", "VariationSteps", "Variations"],
                after.Keys.Except(before.Keys).Order(StringComparer.Ordinal));
            return 0;
        });
    }

    // Each table with its columns: name, type, not null, default and primary key, plus its foreign keys.
    internal static async Task<Dictionary<string, string>> SchemaAsync(DbContext database)
    {
        var connection = database.Database.GetDbConnection();
        await connection.OpenAsync(Token);
        try
        {
            var schema = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT m.name,
                    (SELECT group_concat(c.name || ':' || c.type || ':' || c."notnull" || ':' || ifnull(c.dflt_value, '') || ':' || c.pk, ';') FROM pragma_table_info(m.name) c),
                    (SELECT ifnull(group_concat(f."from" || '>' || f."table" || '.' || f."to" || ':' || f.on_delete, ';'), '') FROM pragma_foreign_key_list(m.name) f)
                FROM sqlite_master m
                WHERE m.type = 'table' AND m.name NOT LIKE 'sqlite_%'
                """;
            await using var reader = await command.ExecuteReaderAsync(Token);
            while (await reader.ReadAsync(Token))
            {
                schema[reader.GetString(0)] = $"{reader.GetString(1)}|{reader.GetString(2)}";
            }

            return schema;
        }
        finally
        {
            await connection.CloseAsync();
        }
    }
}
