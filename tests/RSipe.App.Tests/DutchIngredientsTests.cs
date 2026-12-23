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
    private static readonly IReadOnlyList<PackSizeSeedRow> Packs = PackSizeSeed.Read(PackSizeSeed.Dutch);
    private static readonly IReadOnlyList<ShortNamesSeedRow> Words = ShortNamesSeed.Read(ShortNamesSeed.Dutch);
    private static readonly IReadOnlyList<LabelChangeSeedRow> Labels = LabelChangeSeed.Read(LabelChangeSeed.Dutch);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(IngredientSeed.Dutch, "ae1b5f62c1a302cabbe0d13398977a738bc62e3565b6db7594106113f7e5bdd8")]
    [InlineData(NevoLinkSeed.Dutch, "48d681f7529963417cabfafcdb7eb5973b7c196ad2016c1d252ed8f1ad5f58f5")]
    [InlineData(GramsPerPieceSeed.Dutch, "5d744f6c6b1a43cf6a4c53d66ff852ec31b44d2d5e64f8a870db1f521734e085")]
    [InlineData(GramsPerCupSeed.Dutch, "440f3fa55d7dff70ba27ee222f24ba1c619ccbe4c8cb9e0d23a09cc7a10d77d4")]
    [InlineData(PackSizeSeed.Dutch, "2c9e58c6e045ae42fc633c95adc811a91c9048f21767f234b730892b0b489de5")]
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
        Assert.All(Packs, pack => Assert.Equal((pack.Pack, pack.Unit), (stored[pack.NameEnNormalized].PackAmount, stored[pack.NameEnNormalized].PackUnit)));
        // RemoveCustardWord takes the word of custard powder away.
        Assert.All(Words.Where(words => words.NameEnNormalized != "custard powder"), words => Assert.Equal(words.Stored, stored[words.NameEnNormalized].ShortNames));
        Assert.Null(stored["custard powder"].ShortNames);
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

            // Recipes: 1 shows bread (labels change), 2 the typed peach, 3 parmesan (the admin's: it keeps its labels),
            // 4 salt (no change), 5 bread in two lines.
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

            // Recipes that show bread outside their own lines: 6 in a variation, 7 in a contributed variation, 8 as the
            // ingredient a contributed variation replaces.
            foreach (var recipe in new[] { 6, 7, 8 })
            {
                await database.Database.ExecuteSqlAsync(
                    $"INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) VALUES ({recipe}, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            }
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Variations (Id, RecipeId, Position, Name, Code) VALUES (1, 6, 0, 'With bread', 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO VariationChanges (VariationId, Position, Kind, IngredientId, Unit, DontScale) SELECT 1, 0, 0, Id, 0, 0 FROM Ingredients WHERE NameEnNormalized = 'bread'", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO ContributedVariations (Id, RecipeId, CreatorId, CreatedAt, UpdatedAt, Name, Code) VALUES (1, 7, 7, '2026-12-01', '2026-12-01', 'With bread', 0), (2, 8, 7, '2026-12-01', '2026-12-01', 'Without bread', 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO ContributedVariationChanges (ContributionId, Position, Kind, IngredientId, WasUnit, Unit, DontScale) SELECT 1, 0, 0, Id, 0, 0, 0 FROM Ingredients WHERE NameEnNormalized = 'bread'", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO ContributedVariationChanges (ContributionId, Position, Kind, WasIngredientId, WasUnit, Unit, DontScale) SELECT 2, 0, 0, Id, 0, 0, 0 FROM Ingredients WHERE NameEnNormalized = 'bread'", Token);

            // The admin removed currants once: the label change leaves a row with that name alone.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameEnNormalized, RemovedAt) VALUES (9998, 'currants', '2026-12-18 10:00:00')", Token);
            var currants = await LabelsAsync(database, "currants");
            var before = await LabelsAsync(database, "parmesan");

            await migrator.MigrateAsync(target, Token);

            var peach = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == "peach", Token);
            Assert.Equal((9001, "perzik", true), (peach.Id, peach.NameNl, peach.LabelsVerified));
            Assert.Equal(0, await database.Ingredients.CountAsync(row => row.NameEnNormalized == "pomegranate", Token));
            var nectarine = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == "nectarine", Token);
            Assert.Equal((null, null, null, 3), (nectarine.NameNl, nectarine.NevoCode, nectarine.GramsPerPiece, (int)nectarine.Diet!));
            var fig = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameNlNormalized == "vijg", Token);
            Assert.Equal((null, false), (fig.NameEn, fig.LabelsVerified));
            Assert.Equal(before, await LabelsAsync(database, "parmesan"));
            Assert.Equal(currants, await LabelsAsync(database, "currants"));

            var stamps = await database.Recipes.AsNoTracking().OrderBy(row => row.Id).Select(row => row.ContentStamp).ToListAsync(Token);
            Assert.Equal([1, 1, 0, 0, 1, 1, 1, 1], stamps);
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

    [Theory]
    [InlineData("en", "200 ml custard", null)]
    [InlineData("nl", "200 ml custard", null)]
    [InlineData("en", "200 g custard powder", "custard powder")]
    [InlineData("nl", "200 g custardpoeder", "custard powder")]
    public async Task Import_Custard_IsNotCustardPowder(string language, string line, string? found)
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        var catalogue = await factory.WithDatabaseAsync(CatalogueAsync);
        var parser = new RSipe.Lib.Import.IngredientLineParser(catalogue, new Dictionary<int, int>(), language);

        var ingredient = parser.Parse(line).Ingredient;

        Assert.Equal(found, ingredient is null ? null : catalogue.Single(row => row.Id == ingredient.Id).NameEn);
    }

    // The admin's words stay. A row the admin edited for something else still loses the seeded word.
    [Theory]
    [InlineData("vla;custard", "vla;custard", 0)]
    [InlineData("custard", null, 1)]
    public async Task Migrate_RemoveCustardWord_ClearsOnlyTheSeededWord(string words, string? expected, int stamp)
    {
        await using var factory = new AppFactory();
        var stored = await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_RemoveCustardWord", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            await database.Database.ExecuteSqlAsync(
                $"UPDATE Ingredients SET ShortNames = {words}, EditedByAdminAt = '2026-12-18 10:00:00' WHERE NameEnNormalized = 'custard powder'", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Recipes (Id, AuthorId, Name, NameNormalized, Types, YieldAmount, YieldUnit, StepLayout, SourceKind, CreatedAt, UpdatedAt, Version) VALUES (1, 7, 'Soup', 'soup', 1, 4, 0, 0, 0, '2026-12-01', '2026-12-01', 1)", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO RecipeIngredients (RecipeId, Position, IngredientId, Unit, DontScale) SELECT 1, 0, Id, 0, 0 FROM Ingredients WHERE NameEnNormalized = 'custard powder'", Token);

            await migrator.MigrateAsync(target, Token);

            Assert.Equal(stamp, await database.Recipes.AsNoTracking().Select(row => row.ContentStamp).SingleAsync(Token));
            return await database.Ingredients.AsNoTracking().Where(row => row.NameEnNormalized == "custard powder").Select(row => row.ShortNames).SingleAsync(Token);
        });

        Assert.Equal(expected, stored);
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

    private static async Task<(DietLevel?, Allergens?)> LabelsAsync(RSipeDbContext database, string name)
    {
        var row = await database.Ingredients.AsNoTracking().SingleAsync(row => row.NameEnNormalized == name, Token);
        return (row.Diet, row.Allergens);
    }

    [Theory]
    [InlineData("wrong,header\nbread,vegan,gluten,soy\n")]
    [InlineData("name_en,diet,allergens,reason\nbread,vegan,gluten\n")]
    [InlineData("name_en,diet,allergens,reason\nbread,plant,gluten,read\n")]
    [InlineData("name_en,diet,allergens,reason\nbread,vegan,wheat,read\n")]
    [InlineData("name_en,diet,allergens,reason\nbread,vegan,gluten,\n")]
    public void Parse_ABrokenLabelChangeFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => LabelChangeSeed.Parse(csv, "test.csv"));
    }
}
