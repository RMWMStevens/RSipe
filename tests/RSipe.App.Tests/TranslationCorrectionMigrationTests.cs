using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The correction migration only adds three nullable columns to TextTranslations, so the release before it keeps running on the
/// new schema (docs/migrations.md, rule 1).
/// </summary>
public sealed class TranslationCorrectionMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_OnlyAddsThreeNullableColumns()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddTranslationCorrections", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            Assert.Equal(before.Keys.Order(), after.Keys.Order());
            foreach (var table in before.Keys.Where(table => table != "TextTranslations"))
            {
                Assert.Equal(before[table], after[table]);
            }

            // The table keeps its foreign keys, and gains three nullable columns without a default.
            Assert.Equal(before["TextTranslations"].Split('|')[1], after["TextTranslations"].Split('|')[1]);
            var added = after["TextTranslations"].Split('|')[0].Split(';')
                .Except(before["TextTranslations"].Split('|')[0].Split(';'))
                .Order(StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(new[] { "CorrectedAt:TEXT:0::0", "CorrectedById:INTEGER:0::0", "MachineText:TEXT:0::0" }, added);
            return 0;
        });
    }
}
