using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Seed;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.App.Tests;

public sealed class SwapSeedTests
{
    private const string Header = "from_en,to_en,factor,unit,tip_en,tip_nl\n";

    private static readonly IReadOnlyList<SwapSeedRow> Rows = SwapSeed.Read(SwapSeed.First);

    private static readonly IReadOnlyList<IngredientSeedRow> Plants = IngredientSeed.Read(SwapSeed.PlantIngredients);

    private static readonly IReadOnlyList<IngredientSeedRow> Catalogue = [.. IngredientSeed.Read(IngredientSeed.First), .. Plants];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string HashOf(string fileName) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(fileName))));

    [Fact]
    public void First_IsTheFileTheMigrationInserted()
    {
        // A new database runs AddIngredientSwaps again, so an edited file would give it other rows than rsipe.com.
        Assert.True(HashOf(SwapSeed.First) == "dd99b9c8b5eb8c3f8f83950145ffafb5f503cf7893a2c08041c687b4083d5bae",
            $"{SwapSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
        Assert.True(HashOf(SwapSeed.PlantIngredients) == "01f7859cef2e1dcd8db850d17e6046d863e1a3874e5193ef187e0bd50cd9e444",
            $"{SwapSeed.PlantIngredients} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_PlantIngredients_ClashWithNoNameOfTheFirstSeedList_AndAreVegan()
    {
        var first = IngredientSeed.Read(IngredientSeed.First);
        var taken = first.SelectMany(row => new[] { row.NameNlNormalized, row.NameEnNormalized }).ToHashSet(StringComparer.Ordinal);

        Assert.All(Plants, row =>
        {
            Assert.DoesNotContain(row.NameNlNormalized, taken);
            Assert.DoesNotContain(row.NameEnNormalized, taken);
            Assert.Equal(DietLevel.Vegan, row.Diet);
        });
        Assert.Equal(Plants.Count, Plants.Select(row => row.NameEnNormalized).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Plants.Count, Plants.Select(row => row.NameNlNormalized).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Read_EveryRowNamesTwoIngredientsOfTheCatalogue_AndOnlyTheFirstSeedListHasNonVeganOnes()
    {
        var byEnglish = Catalogue.ToDictionary(row => row.NameEnNormalized, StringComparer.Ordinal);

        Assert.All(Rows, row =>
        {
            Assert.True(byEnglish.ContainsKey(row.FromEnNormalized), $"'{row.FromEn}' is not in the catalogue.");
            Assert.True(byEnglish.ContainsKey(row.ToEnNormalized), $"'{row.ToEn}' is not in the catalogue.");
            Assert.Equal(DietLevel.Vegan, byEnglish[row.ToEnNormalized].Diet);
            Assert.NotEqual(DietLevel.Vegan, byEnglish[row.FromEnNormalized].Diet);
        });
    }

    [Fact]
    public void Read_NoSwapIsFromAnIngredientThatIsAlsoANewIngredient()
    {
        var plants = Plants.Select(row => row.NameEnNormalized).ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain(Rows, row => plants.Contains(row.FromEnNormalized));
    }

    [Fact]
    public void Read_CountsThePositionPerIngredient_InTheOrderOfTheFile()
    {
        var milk = Rows.Where(row => row.FromEn == "milk").ToList();

        Assert.Equal([("soy drink", 0), ("oat drink", 1)], milk.Select(row => (row.ToEn, row.Position)));
        Assert.Equal(0, Rows.Single(row => row.FromEn == "egg").Position);
    }

    [Fact]
    public void Read_TheEggSwapIsInMillilitres_AndTheParmesanOneIsHalf()
    {
        var egg = Rows.Single(row => row.FromEn == "egg");
        var parmesan = Rows.First(row => row.FromEn == "parmesan");

        Assert.Equal((45m, Unit.Millilitre), (egg.Factor, egg.Unit));
        Assert.Equal((0.5m, null), (parmesan.Factor, parmesan.Unit));
    }

    [Theory]
    [InlineData("butter,butter,1,,,\n", "SameIngredient")]
    [InlineData("butter,milk,0,,,\n", "Factor")]
    [InlineData("butter,milk,1,furlong,,\n", "furlong")]
    [InlineData("butter,milk,x,,,\n", "not a number")]
    [InlineData("butter,milk,1,,,\nbutter,milk,2,,,\n", "twice")]
    [InlineData("butter,milk,1,\n", "fields")]
    [InlineData(",milk,1,,,\n", "empty")]
    [InlineData("butter,\"milk\",1,,,\n", "quote")]
    public void Parse_ABrokenRow_ThrowsWithTheLine(string row, string reason)
    {
        var error = Assert.Throws<InvalidDataException>(() => SwapSeed.Parse(Header + row, "test.csv"));

        Assert.Contains("test.csv, line", error.Message, StringComparison.Ordinal);
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_AWrongHeader_Throws()
    {
        Assert.Throws<InvalidDataException>(() => SwapSeed.Parse("from,to\nbutter,milk\n", "test.csv"));
    }

    [Fact]
    public async Task Migration_FillsTheTable_WithTheSeedRows_AndTheLabelledPlantIngredients()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);

        await app.WithDatabaseAsync(async database =>
        {
            var swaps = await database.IngredientSwaps.AsNoTracking().OrderBy(swap => swap.Id).ToListAsync(Token);
            var ingredients = await database.Ingredients.AsNoTracking().ToDictionaryAsync(ingredient => ingredient.Id, Token);

            Assert.Equal(Rows.Count, swaps.Count);
            for (var index = 0; index < Rows.Count; index++)
            {
                Assert.Equal((Rows[index].FromEn, Rows[index].ToEn, Rows[index].Factor, Rows[index].Unit, Rows[index].TipNl, Rows[index].TipEn, Rows[index].Position),
                    (ingredients[swaps[index].FromIngredientId].NameEn, ingredients[swaps[index].ToIngredientId].NameEn, swaps[index].Factor, swaps[index].Unit, swaps[index].TipNl, swaps[index].TipEn, swaps[index].Position));
            }

            var plant = ingredients.Values.Single(ingredient => ingredient.NameEn == "oat drink");
            Assert.Equal((DietLevel.Vegan, Allergens.Gluten, true), (plant.Diet, plant.Allergens, plant.LabelsVerified));
            Assert.Equal(Plants.Count, ingredients.Values.Count(ingredient => Plants.Any(row => row.NameEn == ingredient.NameEn)));
            return 0;
        });
    }

    [Fact]
    public void Read_EverySwap_FitsTheVeganDietThroughItsNewIngredient()
    {
        // A swap to an ingredient that the very diet it exists for avoids would never be picked.
        var byEnglish = Catalogue.ToDictionary(row => row.NameEnNormalized, StringComparer.Ordinal);
        var vegan = FoodRules.None with { Diet = DietLevel.Vegan };

        Assert.All(Rows, row =>
        {
            var to = byEnglish[row.ToEnNormalized];
            var name = new IngredientName(0, to.NameNl, null, to.NameEn, null, to.Diet, to.Allergens);
            Assert.Equal(FoodRuleStatus.Fits, FoodRuleCheck.Of(vegan, name).Status);
        });
    }
}
