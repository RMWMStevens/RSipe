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
    [InlineData(IngredientSeed.NevoAdditions, "ee9c33f9474af88911890691b5061cd11a814a278383e68e2c0daa127576df7d")]
    [InlineData(NevoLinkSeed.Additions, "0bfa740741451521e6c9eaa7d9f539499ae3de6719936a1a74590b7e8917c702")]
    [InlineData(GramsPerPieceSeed.Additions, "6a1f0bb65ca50eb0a4a02361649682ed45543eacb703912024081670227196ae")]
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

        Assert.All(Added, seed =>
        {
            var row = stored[seed.NameEnNormalized];
            Assert.Equal((seed.NameNl, seed.PluralNl, seed.NameEn, seed.PluralEn), (row.NameNl, row.PluralNl, row.NameEn, row.PluralEn));
            Assert.Equal((seed.Diet, seed.Allergens, seed.Section, seed.IsStaple, true), (row.Diet, row.Allergens, row.Section, row.IsStaple, row.LabelsVerified));
            Assert.Equal(Links.Single(link => link.NameEnNormalized == seed.NameEnNormalized).Code, row.NevoCode);
            Assert.Equal(Pieces.SingleOrDefault(piece => piece.NameEnNormalized == seed.NameEnNormalized)?.Grams, row.GramsPerPiece);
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
            return 0;
        });
    }
}
