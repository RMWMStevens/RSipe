using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

/// <summary>
/// The seed files with the common foods from the NEVO review (rows, NEVO links, weights per piece and one moved link), and the
/// migration <c>AddNevoAdditions</c> that writes them (docs/features/nutrition.md). Like the other seed files, a file never
/// changes once a migration uses it.
/// </summary>
public sealed class NevoAdditionsTests
{
    private static readonly IReadOnlyList<IngredientSeedRow> Added = IngredientSeed.Read(IngredientSeed.NevoAdditions);
    private static readonly IReadOnlyList<NevoLinkSeedRow> Links = NevoLinkSeed.Read(NevoLinkSeed.Additions);
    private static readonly IReadOnlyList<GramsPerPieceSeedRow> Pieces = GramsPerPieceSeed.Read(GramsPerPieceSeed.Additions);
    private static readonly IReadOnlyList<NevoLinkSeedRow> MinceFix = NevoLinkSeed.Read(NevoLinkSeed.MinceFix);
    private static readonly HashSet<int> FoodCodes = [.. NevoFoodSeed.Read(NevoFoodSeed.First).Select(food => food.Code)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(IngredientSeed.NevoAdditions, "4d60bb6e3fc0468441bb91e8ba5881c365ae29e7dbd1477f69feb1cac0219e4c")]
    [InlineData(NevoLinkSeed.Additions, "5ee23803ec6e7a2deb244835537e999d77dda264d7f5459367d800e78c1290d5")]
    [InlineData(GramsPerPieceSeed.Additions, "b238447d41eb41ada9d151acf5e3862221d9647aa3d247e6c8b61b197497c220")]
    [InlineData(NevoLinkSeed.MinceFix, "c08fcd2e93fe3cef9cd7105813379e3f83a7d4906d72f055d912497f0fa87eb7")]
    public void Files_AreTheOnesTheMigrationUsed(string file, string expected)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(file))));

        // A new database runs AddNevoAdditions again, so an edited file would give it other values than rsipe.com.
        Assert.True(expected == hash, $"{file} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Added_AreAboutFiftyRows_WithPluralsInPairs()
    {
        Assert.InRange(Added.Count, 40, 60);
        Assert.All(Added, row => Assert.Equal(row.PluralNl is null, row.PluralEn is null));
    }

    [Fact]
    public void Added_NoNameIsOneOfAnEarlierSeedRow_OrOfAnotherAddedRow()
    {
        var earlier = IngredientSeed.Read(IngredientSeed.First).Concat(IngredientSeed.Read(SwapSeed.PlantIngredients)).ToList();
        var taken = earlier
            .SelectMany(row => new[] { row.NameNl, row.PluralNl, row.NameEn, row.PluralEn })
            .Concat(ShortNamesSeed.Read(ShortNamesSeed.First).SelectMany(row => row.ShortNames))
            .OfType<string>()
            .Select(TextNormalizer.Normalize)
            .ToHashSet(StringComparer.Ordinal);

        var added = Added.Select(row => new[] { row.NameNl, row.PluralNl, row.NameEn, row.PluralEn }.OfType<string>().Select(TextNormalizer.Normalize).Distinct(StringComparer.Ordinal).ToList()).ToList();

        Assert.DoesNotContain(added.SelectMany(names => names), taken.Contains);
        Assert.Empty(added.SelectMany(names => names).GroupBy(name => name, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key));
    }

    [Fact]
    public void Links_HoldEveryAddedRowOnce_WithAFoodOfTheNevoFile_AndTheEvidenceForItsLabels()
    {
        Assert.Equal(Added.Select(row => row.NameEnNormalized).Order(StringComparer.Ordinal), Links.Select(row => row.NameEnNormalized).Order(StringComparer.Ordinal));
        Assert.All(Links, row =>
        {
            Assert.Contains(row.Code!.Value, FoodCodes);
            Assert.Contains(row.Confidence, new[] { "high", "medium" });
            Assert.Contains("; labels: ", row.Note, StringComparison.Ordinal);
        });
        Assert.Equal(Links.Count, Links.Select(row => row.Code).Distinct().Count());
    }

    [Fact]
    public void Pieces_NameAddedRowsOnce_AndAreEstimates()
    {
        var names = Added.Select(row => row.NameEnNormalized).ToHashSet(StringComparer.Ordinal);

        Assert.All(Pieces, row => Assert.Contains(row.NameEnNormalized, names));
        Assert.Equal(Pieces.Count, Pieces.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
        Assert.All(Pieces, row => Assert.StartsWith("estimate", row.Source, StringComparison.Ordinal));
        // A row with plurals is counted in pieces, so it needs a weight.
        Assert.All(Added.Where(row => row.PluralEn is not null), row => Assert.Contains(row.NameEnNormalized, Pieces.Select(piece => piece.NameEnNormalized)));
    }

    [Fact]
    public void MinceFix_MovesVegetarianMinceToAnotherNevoFood()
    {
        var fix = Assert.Single(MinceFix);
        var first = NevoLinkSeed.Read(NevoLinkSeed.First).Single(row => row.NameEnNormalized == fix.NameEnNormalized);

        Assert.Equal("vegetarian mince", fix.NameEnNormalized);
        Assert.Contains(fix.Code!.Value, FoodCodes);
        Assert.NotEqual(first.Code, fix.Code);
    }

    [Fact]
    public async Task Migrate_AddsTheRowsWithLabelsLinksAndWeights_AndMovesTheMinceLink()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);

        var stored = await factory.WithDatabaseAsync(async database =>
            await database.Ingredients.AsNoTracking().ToDictionaryAsync(row => row.NameEnNormalized!, Token));
        // AddDutchIngredients changes some labels and weights of these rows afterwards.
        var relabelled = LabelChangeSeed.Read(LabelChangeSeed.Dutch).ToDictionary(row => row.NameEnNormalized, StringComparer.Ordinal);
        var reweighed = GramsPerPieceSeed.Read(GramsPerPieceSeed.Dutch).ToDictionary(row => row.NameEnNormalized, row => row.Grams, StringComparer.Ordinal);

        Assert.All(Added, seed =>
        {
            var row = stored[seed.NameEnNormalized];
            Assert.Equal((seed.NameNl, seed.PluralNl, seed.NameEn, seed.PluralEn), (row.NameNl, row.PluralNl, row.NameEn, row.PluralEn));
            var (diet, allergens) = relabelled.TryGetValue(seed.NameEnNormalized, out var label) ? (label.Diet, label.Allergens) : (seed.Diet, seed.Allergens);
            Assert.Equal((diet, allergens, seed.Section, seed.IsStaple, true), (row.Diet, row.Allergens, row.Section, row.IsStaple, row.LabelsVerified));
            Assert.Equal(Links.Single(link => link.NameEnNormalized == seed.NameEnNormalized).Code, row.NevoCode);
            var grams = reweighed.TryGetValue(seed.NameEnNormalized, out var changed) ? changed : Pieces.SingleOrDefault(piece => piece.NameEnNormalized == seed.NameEnNormalized)?.Grams;
            Assert.Equal(grams, row.GramsPerPiece);
        });
        Assert.Equal(MinceFix.Single().Code, stored["vegetarian mince"].NevoCode);
    }

    [Fact]
    public async Task Migrate_TakesOverATypedRow_ButNotARemovedNameOrTheAdminsWork()
    {
        await using var factory = new AppFactory();
        await factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddNevoAdditions", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            // A member typed pear. The admin removed quinoa, and edited mango and vegetarian mince.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple) VALUES ('Pear', 'pear', 0, 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameEnNormalized, RemovedAt) VALUES (9999, 'quinoa', '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple, Diet, EditedByAdminAt) VALUES ('Mango', 'mango', 1, 0, 0, 3, '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync("UPDATE Ingredients SET EditedByAdminAt = '2026-12-18 10:00:00' WHERE NameEnNormalized = 'vegetarian mince'", Token);
            // The admin saved a typed row without labels (edited, not verified), and a member typed the Dutch name of a removed one.
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameNl, NameNlNormalized, LabelsVerified, Section, IsStaple, EditedByAdminAt) VALUES ('kiwi', 'kiwi', 0, 0, 0, '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameEnNormalized, RemovedAt) VALUES (9998, 'tahini', '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (NameNl, NameNlNormalized, LabelsVerified, Section, IsStaple) VALUES ('tahin', 'tahin', 0, 0, 0)", Token);
            // The same for an English name: an edited row without labels, and one whose Dutch name is removed.
            await database.Database.ExecuteSqlRawAsync(
                "INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple, EditedByAdminAt) VALUES ('Lamb', 'lamb', 0, 0, 0, '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO RemovedIngredients (OldId, NameNlNormalized, RemovedAt) VALUES (9997, 'kalkoenfilet', '2026-12-18 10:00:00')", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Ingredients (NameEn, NameEnNormalized, LabelsVerified, Section, IsStaple) VALUES ('Turkey fillet', 'turkey fillet', 0, 0, 0)", Token);
            var mince = await database.Database.SqlQueryRaw<int>("SELECT NevoCode AS \"Value\" FROM Ingredients WHERE NameEnNormalized = 'vegetarian mince'").SingleAsync(Token);

            await migrator.MigrateAsync(target, Token);

            var rows = await database.Ingredients.AsNoTracking().Where(row => new[] { "pear", "quinoa", "mango", "vegetarian mince" }.Contains(row.NameEnNormalized!)).ToListAsync(Token);
            var pear = Assert.Single(rows, row => row.NameEnNormalized == "pear");
            Assert.True(pear.LabelsVerified);
            Assert.Equal("peer", pear.NameNl);
            Assert.Equal(Links.Single(link => link.NameEnNormalized == "pear").Code, pear.NevoCode);
            Assert.DoesNotContain(rows, row => row.NameEnNormalized == "quinoa");
            var mango = Assert.Single(rows, row => row.NameEnNormalized == "mango");
            Assert.Null(mango.NevoCode);
            Assert.Null(mango.GramsPerPiece);
            Assert.Equal(3, (int?)mango.Diet);
            Assert.Equal(mince, Assert.Single(rows, row => row.NameEnNormalized == "vegetarian mince").NevoCode);

            var typed = await database.Ingredients.AsNoTracking().Where(row => row.NameNlNormalized == "kiwi" || row.NameNlNormalized == "tahin").ToListAsync(Token);
            Assert.All(typed, row => Assert.False(row.LabelsVerified));
            Assert.All(typed, row => Assert.Null(row.NameEn));
            Assert.Equal(2, typed.Count);
            Assert.Equal(0, await database.Ingredients.CountAsync(row => row.NameEnNormalized == "kiwi" || row.NameEnNormalized == "tahini", Token));
            var typedEnglish = await database.Ingredients.AsNoTracking().Where(row => row.NameEnNormalized == "lamb" || row.NameEnNormalized == "turkey fillet").ToListAsync(Token);
            Assert.Equal(2, typedEnglish.Count);
            Assert.All(typedEnglish, row => Assert.False(row.LabelsVerified));
            Assert.All(typedEnglish, row => Assert.Null(row.NameNl));
            Assert.Equal(0, await database.Ingredients.CountAsync(row => row.NameNlNormalized == "lamsvlees" || row.NameNlNormalized == "kalkoenfilet", Token));
            return 0;
        });
    }
}
