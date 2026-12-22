using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Seed;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;
using static RSipe.App.Tests.Support.RecipeApiKit;

namespace RSipe.App.Tests;

/// <summary>
/// The seed files with the Dutch kitchen ingredients and the label changes, and the migration <c>AddDutchIngredients</c>
/// that writes them (docs/features/recipe-data.md). Like the other seed files, a file never changes once a migration uses it.
/// </summary>
public sealed class DutchIngredientsTests
{
    private static readonly IReadOnlyList<IngredientSeedRow> Added = IngredientSeed.Read(IngredientSeed.Dutch);
    private static readonly IReadOnlyList<NevoLinkSeedRow> Links = NevoLinkSeed.Read(NevoLinkSeed.Dutch);
    private static readonly IReadOnlyList<GramsPerPieceSeedRow> Pieces = GramsPerPieceSeed.Read(GramsPerPieceSeed.Dutch);
    private static readonly IReadOnlyList<GramsPerCupSeedRow> Cups = GramsPerCupSeed.Read(GramsPerCupSeed.Dutch);
    private static readonly IReadOnlyList<PackSizeSeedRow> Packs = PackSizeSeed.Read(PackSizeSeed.Dutch);
    private static readonly IReadOnlyList<ShortNamesSeedRow> Words = ShortNamesSeed.Read(ShortNamesSeed.Dutch);
    private static readonly IReadOnlyList<LabelChangeSeedRow> Labels = LabelChangeSeed.Read(LabelChangeSeed.Dutch);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(IngredientSeed.Dutch, "ae1b5f62c1a302cabbe0d13398977a738bc62e3565b6db7594106113f7e5bdd8")]
    [InlineData(NevoLinkSeed.Dutch, "9a85ca4c0d4f076baf1dd482d3b62b6e7b5c96aafdfcd533f30005c5310e0f68")]
    [InlineData(GramsPerPieceSeed.Dutch, "efa51e38a5443162214c4916b4962925f9d323257dacddfdf2f935b13efc2552")]
    [InlineData(GramsPerCupSeed.Dutch, "9106ddaaaee2d133ff408b632e6bbc2d6d240abc8f2d477b48c147ca68e5ee9c")]
    [InlineData(PackSizeSeed.Dutch, "d1b213dddbba301d56be129f9e99275f59e68a3feade313dc32f529bc7bcf893")]
    [InlineData(ShortNamesSeed.Dutch, "af364a6154def9e0994470ab43965660e670fef713dd8175ff4752f93d12be7f")]
    [InlineData(LabelChangeSeed.Dutch, "0446b3d5b92c7731b1e55f4ade4144b97f59f6e0c37fc3e2bc4270a8c2df68bb")]
    public void Files_AreTheOnesTheMigrationUsed(string file, string expected)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(file))));

        // A new database runs AddDutchIngredients again, so an edited file would give it other values than rsipe.com.
        Assert.True(expected == hash, $"{file} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public async Task Migrate_AddsTheRows_AndChangesTheOldOnes()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);

        var stored = await factory.WithDatabaseAsync(async database =>
            await database.Ingredients.AsNoTracking().ToDictionaryAsync(row => row.NameEnNormalized!, Token));

        Assert.Equal(265, Added.Count);
        Assert.All(Added, seed =>
        {
            var row = stored[seed.NameEnNormalized];
            Assert.Equal((seed.NameNl, seed.PluralNl, seed.NameEn, seed.PluralEn), (row.NameNl, row.PluralNl, row.NameEn, row.PluralEn));
            Assert.Equal((seed.Diet, seed.Allergens, seed.Section, seed.IsStaple, true), (row.Diet, row.Allergens, row.Section, row.IsStaple, row.LabelsVerified));
        });
        Assert.All(Links, link => Assert.Equal(link.Code, stored[link.NameEnNormalized].NevoCode));
        Assert.All(Pieces, piece => Assert.Equal(piece.Grams, stored[piece.NameEnNormalized].GramsPerPiece));
        Assert.All(Cups, cup => Assert.Equal(cup.Grams, stored[cup.NameEnNormalized].GramsPerCup));
        Assert.All(Packs, pack => Assert.Equal((pack.Pack, pack.Unit), (stored[pack.NameEnNormalized].PackAmount, stored[pack.NameEnNormalized].PackUnit)));
        Assert.All(Words, words => Assert.Equal(words.Stored, stored[words.NameEnNormalized].ShortNames));
        Assert.Equal(13, Labels.Count);
        Assert.All(Labels, label => Assert.Equal((label.Diet, label.Allergens), (stored[label.NameEnNormalized].Diet, stored[label.NameEnNormalized].Allergens)));
        Assert.Equal(DietLevel.Meat, stored["parmesan"].Diet);
    }

    [Fact]
    public async Task Migrate_TakesOverTypedRows_LeavesTheAdminsWork_AndRaisesTheStampsOfRecipesThatShowAChange()
    {
        await using var factory = new AppFactory();
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddDutchIngredients", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            // A member typed peach. The admin removed pomegranate, edited parmesan and nectarine, and saved a typed fig without labels.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (Id, NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple) VALUES (9001, 'Peach', 'peach', 0, 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameEnNormalized, RemovedAt) VALUES (9999, 'pomegranate', '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET EditedByAdminAt = '2026-12-18 10:00:00' WHERE NameEnNormalized = 'parmesan'", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple, Diet, EditedByAdminAt) VALUES ('Nectarine', 'nectarine', 1, 0, 0, 3, '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameNl, NameNlNormalized, LabelsVerified, Section, IsStaple, EditedByAdminAt) VALUES ('vijg', 'vijg', 0, 0, 0, '2026-12-18 10:00:00')", Token);

            // Recipes: 1 shows bread (labels change), 2 the typed peach, 3 parmesan (the admin's: it keeps its labels, but gets
            // a cup weight, which the admin's page does not edit), 4 salt (no change), 5 bread in two lines.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            foreach (var (recipe, ingredient) in new[] { (1, "bread"), (2, "peach"), (3, "parmesan"), (4, "salt"), (5, "bread") })
            {
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) VALUES ({recipe}, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO RecipeIngredients (RecipeId, Position, IngredientId, Unit, DontScale) SELECT {recipe}, 0, Id, 0, 0 FROM Ingredients WHERE NameEnNormalized = {ingredient}", Token);
            }
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO RecipeIngredients (RecipeId, Position, IngredientId, Unit, DontScale) SELECT 5, 1, Id, 0, 0 FROM Ingredients WHERE NameEnNormalized = 'bread'", Token);
            var before = await ParmesanAsync(database);

            await migrator.MigrateAsync(target, Token);

            var peach = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == "peach", Token);
            Assert.Equal((9001, "perzik", true), (peach.Id, peach.NameNl, peach.LabelsVerified));
            Assert.Equal(0, await database.Ingredients.CountAsync(row => row.NameEnNormalized == "pomegranate", Token));
            var nectarine = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == "nectarine", Token);
            Assert.Equal((null, null, null, 3), (nectarine.NameNl, nectarine.NevoCode, nectarine.GramsPerPiece, (int)nectarine.Diet!));
            var fig = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameNlNormalized == "vijg", Token);
            Assert.Equal((null, false), (fig.NameEn, fig.LabelsVerified));
            Assert.Equal(before, await ParmesanAsync(database));

            var stamps = await database.Recipes.AsNoTracking().OrderBy(row => row.Id).Select(row => row.ContentStamp).ToListAsync(Token);
            Assert.Equal([1, 1, 1, 0, 1], stamps);
            return 0;
        });
    }

    // The words a member could type before: every name and every short word of the catalogue before this migration.
    [Fact]
    public async Task Import_EveryWordThatFoundAnIngredientBefore_StillFindsIt()
    {
        await using var factory = new AppFactory();
        var (before, after) = await CataloguesAsync(factory);
        // A new ingredient has its own name now: "verse abrikozen" and the like are the fresh fruit, "egg noodles" its own
        // row, and "paprika" follows the recipe's language and the unit (PaprikaWord).
        string[] moved = ["abrikoos", "abrikozen", "apricot", "apricots", "egg noodles", "paprika"];

        var oldParser = new RSipe.Lib.Import.IngredientLineParser(before, new Dictionary<int, int>(), "nl");
        var newParser = new RSipe.Lib.Import.IngredientLineParser(after, new Dictionary<int, int>(), "nl");
        var changed = before
            .SelectMany(ingredient => new[] { ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn }.Concat(ingredient.ShortWords))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Where(word => oldParser.Parse(word).Ingredient is { } found && newParser.Parse(word).Ingredient?.Id != found.Id)
            .Where(word => !moved.Contains(TextNormalizer.Normalize(word)))
            .ToList();

        Assert.Empty(changed);
    }

    [Fact]
    public async Task Import_ACatalogueNameThatStartsWithAUnitWord_IsNotCutInTwo()
    {
        await using var factory = new AppFactory();
        var (_, catalogue) = await CataloguesAsync(factory);
        var parser = new RSipe.Lib.Import.IngredientLineParser(catalogue, new Dictionary<int, int>(), "en");

        var cut = catalogue
            .SelectMany(ingredient => new[] { ingredient.NameNl, ingredient.NameEn }.OfType<string>().Select(name => (ingredient.Id, name)))
            .Where(pair => TextNormalizer.Normalize(pair.name) != "paprika")
            .Where(pair => parser.Parse($"1 {pair.name}").Ingredient?.Id != pair.Id)
            .Select(pair => pair.name)
            .ToList();

        Assert.Empty(cut);
    }

    // The catalogue without and with AddDutchIngredients.
    private static async Task<(IngredientName[] Before, IngredientName[] After)> CataloguesAsync(AppFactory factory) =>
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddDutchIngredients", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await CatalogueAsync(database);
            await migrator.MigrateAsync(target, Token);
            return (before, await CatalogueAsync(database));
        });

    private static async Task<IngredientName[]> CatalogueAsync(RSipeDbContext database) =>
        [.. (await database.Ingredients.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Token))
            .Select(row => new IngredientName(row.Id, row.NameNl, row.PluralNl, row.NameEn, row.PluralEn, ShortNames: row.ShortNames))];

    private static async Task<(DietLevel?, Allergens?)> ParmesanAsync(RSipeDbContext database)
    {
        var row = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == "parmesan", Token);
        return (row.Diet, row.Allergens);
    }
}
