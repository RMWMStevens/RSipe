using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;

namespace RSipe.App.Tests;

/// <summary>
/// The NEVO foods, the links from the seed ingredients to them, and the weights per piece, with the migrations that write them
/// (docs/features/nutrition.md). Like the other seed files, a file never changes once a migration uses it.
/// </summary>
public sealed class NevoSeedTests
{
    private const string FoodHeader = "nevo_code|name_nl|name_en|kcal|protein_g|carbohydrate_g|fat_g\n";
    private const string LinkHeader = "name_en,nevo_code,confidence,note\n";
    private const string PieceHeader = "name_en,grams_per_piece,confidence,source\n";

    private static readonly IReadOnlyList<NevoFoodSeedRow> Foods = NevoFoodSeed.Read(NevoFoodSeed.First);
    private static readonly IReadOnlyList<NevoLinkSeedRow> Links = NevoLinkSeed.Read(NevoLinkSeed.First);
    private static readonly IReadOnlyList<GramsPerPieceSeedRow> Pieces = GramsPerPieceSeed.Read(GramsPerPieceSeed.First);
    private static readonly IReadOnlyList<NevoLinkSeedRow> LinkFixes = NevoLinkSeed.Read(NevoLinkSeed.Fixes);
    private static readonly IReadOnlyList<GramsPerPieceSeedRow> PieceFixes = GramsPerPieceSeed.Read(GramsPerPieceSeed.Fixes);

    // Every ingredient the earlier seeds put in the catalogue: the first list and the plant ingredients of the swaps.
    private static readonly IReadOnlyList<string> SeedNames =
        [.. IngredientSeed.Read(IngredientSeed.First).Concat(IngredientSeed.Read(SwapSeed.PlantIngredients)).Select(row => row.NameEnNormalized)];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(NevoFoodSeed.First)]
    [InlineData(NevoLinkSeed.First)]
    [InlineData(GramsPerPieceSeed.First)]
    [InlineData(NevoLinkSeed.Fixes)]
    [InlineData(GramsPerPieceSeed.Fixes)]
    public void Files_AreTheOnesTheMigrationUsed(string file)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(file))));

        // A new database runs AddNutrition and FixNevoLinks again, so an edited file would give it other values than rsipe.com.
        Assert.True(Hashes[file] == hash, $"{file} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    private static readonly Dictionary<string, string> Hashes = new()
    {
        [NevoFoodSeed.First] = "ce993a140c828ec9f378200fe17ce66f46599f40ff91fc82d5d7c16e33b5dc42",
        [NevoLinkSeed.First] = "70e076abd18b78eb63087ac30ef5d511b4f2072cf93510493fdaf81b8d4aefab",
        [GramsPerPieceSeed.First] = "72188896df5fb4bcba9daff7d3093ebfafcfa6bf6815119adc49a8ecabb5273c",
        [NevoLinkSeed.Fixes] = "5c380e571ec9e2a7bc07717c462f46f117ae6e02a686de40508a334b0acd96c7",
        [GramsPerPieceSeed.Fixes] = "12967e1f98b65fb92d31af238716992da5ec76299e9c1db09e7625dda68ad560",
    };

    [Fact]
    public void Foods_AreTheWholeNevoTable_WithWholeNumbersOfKcalAndPlausibleValues()
    {
        Assert.Equal(2328, Foods.Count);
        Assert.All(Foods, food =>
        {
            Assert.InRange(food.Kcal, 0, 900);
            Assert.Equal(decimal.Truncate(food.Kcal), food.Kcal);
            Assert.InRange(food.Protein, 0, 100);
            Assert.InRange(food.Carbohydrate, 0, 100);
            Assert.InRange(food.Fat, 0, 100);
        });
        Assert.Equal("Aardappelen rauw", Foods.Single(food => food.Code == 1).NameNl);
    }

    [Fact]
    public void Links_HoldEverySeedIngredientOnce_AndNothingElse()
    {
        Assert.Equal(224, SeedNames.Count);
        Assert.Equal(SeedNames.Order(StringComparer.Ordinal), Links.Select(row => row.NameEnNormalized).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Links_EveryCodeIsAFoodOfTheNevoFile_AndLeftOutRowsSayWhy()
    {
        var codes = Foods.Select(food => food.Code).ToHashSet();

        Assert.All(Links.Where(row => row.Code is not null), row => Assert.Contains(row.Code!.Value, codes));
        Assert.All(Links.Where(row => row.Code is null), row => Assert.StartsWith(NevoLinkSeed.LeftOut, row.Note, StringComparison.Ordinal));
        Assert.InRange(Links.Count(row => row.Code is null), 1, 30);
    }

    [Fact]
    public void Pieces_EveryNameIsASeedIngredient_AndNoNameTwice()
    {
        Assert.All(Pieces, row => Assert.Contains(row.NameEnNormalized, SeedNames));
        Assert.Equal(Pieces.Count, Pieces.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
        Assert.All(Pieces, row => Assert.StartsWith("estimate", row.Source, StringComparison.Ordinal));
    }

    [Fact]
    public void Fixes_NameSeedIngredientsOnce_AndCodesOfTheNevoFile_AndChangeTheirValue()
    {
        var codes = Foods.Select(food => food.Code).ToHashSet();

        Assert.All(LinkFixes, row => Assert.Contains(row.NameEnNormalized, SeedNames));
        Assert.Equal(LinkFixes.Count, LinkFixes.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
        Assert.All(LinkFixes.Where(row => row.Code is not null), row => Assert.Contains(row.Code!.Value, codes));
        Assert.All(LinkFixes.Where(row => row.Code is null), row => Assert.StartsWith(NevoLinkSeed.LeftOut, row.Note, StringComparison.Ordinal));
        Assert.All(PieceFixes, row => Assert.Contains(row.NameEnNormalized, SeedNames));
        Assert.Equal(PieceFixes.Count, PieceFixes.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
        Assert.All(PieceFixes, row => Assert.StartsWith("estimate", row.Source, StringComparison.Ordinal));
        Assert.All(LinkFixes, row => Assert.NotEqual(Links.Single(first => first.NameEnNormalized == row.NameEnNormalized).Code, row.Code));
        Assert.All(PieceFixes, row => Assert.NotEqual(Pieces.Single(first => first.NameEnNormalized == row.NameEnNormalized).Grams, row.Grams));
    }

    [Fact]
    public async Task Migrate_LoadsTheFoods_LinksTheIngredients_AndSetsTheWeights()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);

        var stored = await factory.WithDatabaseAsync(async database => (
            await database.NevoFoods.AsNoTracking().OrderBy(food => food.Code).ToListAsync(Token),
            await database.Ingredients.AsNoTracking().ToListAsync(Token)));

        Assert.Equal(Foods.Select(food => (food.Code, food.NameNl, food.NameEn, food.Kcal, food.Protein, food.Carbohydrate, food.Fat)),
            stored.Item1.Select(food => (food.Code, food.NameNl, food.NameEn, food.Kcal, food.Protein, food.Carbohydrate, food.Fat)));

        // The first files, then the fixes of FixNevoLinks on top, then what AddNevoAdditions and AddDutchIngredients write.
        var links = Links.ToDictionary(row => row.NameEnNormalized, row => row.Code);
        foreach (var link in LinkFixes.Concat(NevoLinkSeed.Read(NevoLinkSeed.MinceFix)).Concat(NevoLinkSeed.Read(NevoLinkSeed.Additions)).Concat(NevoLinkSeed.Read(NevoLinkSeed.Dutch)))
        {
            links[link.NameEnNormalized] = link.Code;
        }

        var pieces = Pieces.ToDictionary(row => row.NameEnNormalized, row => row.Grams);
        foreach (var piece in PieceFixes.Concat(GramsPerPieceSeed.Read(GramsPerPieceSeed.Additions)).Concat(GramsPerPieceSeed.Read(GramsPerPieceSeed.Dutch)))
        {
            pieces[piece.NameEnNormalized] = piece.Grams;
        }

        Assert.Equal(
            links.Where(pair => pair.Value is not null).ToDictionary(),
            stored.Item2.Where(row => row.NevoCode is not null).ToDictionary(row => row.NameEnNormalized!, row => row.NevoCode));
        Assert.Equal(
            pieces,
            stored.Item2.Where(row => row.GramsPerPiece is not null).ToDictionary(row => row.NameEnNormalized!, row => row.GramsPerPiece!.Value));
    }

    [Theory]
    [InlineData("wrong|header\n1|a|b|1|1|1|1\n")]
    [InlineData(FoodHeader + "1|a|b|1|1|1\n")]
    [InlineData(FoodHeader + "x|a|b|1|1|1|1\n")]
    [InlineData(FoodHeader + "1||b|1|1|1|1\n")]
    [InlineData(FoodHeader + "1|a|b|one|1|1|1\n")]
    [InlineData(FoodHeader + "1|a|b|1|1|1|1\n1|c|d|1|1|1|1\n")]
    public void ParseFoods_ABrokenFile_NamesTheProblem(string text)
    {
        Assert.Throws<InvalidDataException>(() => NevoFoodSeed.Parse(text, "test.csv"));
    }

    [Fact]
    public void ParseFoods_ReadsRows_WithAPointAsTheDecimalSeparator()
    {
        var rows = NevoFoodSeed.Parse(FoodHeader + "7|Andijvie rauw|Endive raw|16|1.5|1|0.3\r\n", "test.csv");

        Assert.Equal(new NevoFoodSeedRow(7, "Andijvie rauw", "Endive raw", 16m, 1.5m, 1m, 0.3m), Assert.Single(rows));
    }

    [Theory]
    [InlineData(LinkHeader + "onion,63,sure,raw\n")]
    [InlineData(LinkHeader + "onion,6x,high,raw\n")]
    [InlineData(LinkHeader + "onion,63,high,\n")]
    [InlineData(LinkHeader + "thyme,,low,no thyme in NEVO\n")]
    [InlineData(LinkHeader + "onion,63,high\n")]
    public void ParseLinks_ABrokenFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => NevoLinkSeed.Parse(csv, "test.csv"));
    }

    [Fact]
    public void ParseLinks_ReadsALinkAndALeftOutRow()
    {
        var rows = NevoLinkSeed.Parse(LinkHeader + "Red Onion,63,medium,raw onion\nthyme,,,left out: no thyme\n", "test.csv");

        Assert.Equal([new NevoLinkSeedRow("Red Onion", 63, "medium", "raw onion"), new NevoLinkSeedRow("thyme", null, "", "left out: no thyme")], rows);
        Assert.Equal("red onion", rows[0].NameEnNormalized);
    }

    [Theory]
    [InlineData(PieceHeader + "egg,0,high,estimate\n")]
    [InlineData(PieceHeader + "egg,2001,high,estimate\n")]
    [InlineData(PieceHeader + "egg,50,sure,estimate\n")]
    [InlineData(PieceHeader + "egg,50,high,\n")]
    [InlineData(PieceHeader + "egg,many,high,estimate\n")]
    public void ParsePieces_ABrokenFile_NamesTheProblem(string csv)
    {
        Assert.Throws<InvalidDataException>(() => GramsPerPieceSeed.Parse(csv, "test.csv"));
    }

    [Fact]
    public void ParsePieces_ReadsRows()
    {
        var rows = GramsPerPieceSeed.Parse(PieceHeader + "Egg,50.5,high,estimate: medium egg\n", "test.csv");

        Assert.Equal(new GramsPerPieceSeedRow("Egg", 50.5m, "high", "estimate: medium egg"), Assert.Single(rows));
    }
}
