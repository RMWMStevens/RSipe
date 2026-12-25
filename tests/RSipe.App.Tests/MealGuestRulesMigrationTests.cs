using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The meal guest rules migration only adds columns and a table (docs/migrations.md, rule 1): a meal that is there stays,
/// with no guests.
/// </summary>
public sealed class MealGuestRulesMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_KeepsAMeal_WithoutGuests()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddMealGuestRules", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) " +
                "VALUES (3, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO PlannedMeals (Id, OwnerId, RecipeId, Day, Days, People, Servings, CreatedAt) VALUES (5, 7, 3, '2026-12-08', 1, 2, '2', '2026-12-01')", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Equal(1, await database.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS \"Value\" FROM PlannedMeals WHERE Id = 5 AND GuestDiet IS NULL AND GuestAllergens IS NULL").SingleAsync(Token));
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM PlannedMealGuestIngredients").SingleAsync(Token));
            return 0;
        });
    }
}
