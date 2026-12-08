using System.Security.Cryptography;
using System.Text;
using RSipe.DAL.Seed;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

public sealed class IngredientSeedTests
{
    private const string Header = "name_nl,plural_nl,name_en,plural_en,diet,allergens,section,staple\n";

    // Read throws on an unknown diet, allergen, section or staple value, and on an empty name.
    private static readonly IReadOnlyList<IngredientSeedRow> Rows = IngredientSeed.Read(IngredientSeed.First);

    [Fact]
    public void First_IsTheFileTheMigrationInserted()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(IngredientSeed.ReadText(IngredientSeed.First))));

        // A new database runs AddRecipes again, so an edited file would give it other rows than rsipe.com.
        Assert.True(hash == "29db66138d304a61bff4fdda35cbd5d51a11df6724b4b6d463dce9d8338bdd16",
            $"{IngredientSeed.First} changed. Put the change in a new seed file with a new migration, and leave this file as it was.");
    }

    [Fact]
    public void Read_HasAbout200Rows()
    {
        Assert.InRange(Rows.Count, 180, 230);
    }

    [Fact]
    public void Read_NoTwoRowsShareANormalizedName()
    {
        // The server reuses an ingredient whose name in either language matches a new name, so a name
        // may appear once in both columns together; only a row's own two names may be the same.
        var clashes = Rows
            .SelectMany((row, index) => new[] { row.NameNlNormalized, row.NameEnNormalized }.Distinct(StringComparer.Ordinal).Select(name => (name, index)))
            .GroupBy(entry => entry.name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);

        Assert.Empty(clashes);
    }

    [Fact]
    public void Read_PluralsComeInPairs()
    {
        Assert.All(Rows, row => Assert.Equal(row.PluralNl is null, row.PluralEn is null));
    }

    [Fact]
    public void Read_NamesFitTheirColumns()
    {
        Assert.All(Rows, row =>
        {
            Assert.InRange(row.NameNl.Length, 1, RecipeRules.IngredientNameMax);
            Assert.InRange(row.NameEn.Length, 1, RecipeRules.IngredientNameMax);
            Assert.Equal(row.NameNl.Trim(), row.NameNl);
            Assert.Equal(row.NameEn.Trim(), row.NameEn);
        });
    }

    [Theory]
    [InlineData("ui,uien,onion,onions,vegan,almonds,vegetables-fruit,no", "allergens 'almonds'")]
    [InlineData("ui,uien,onion,onions,vegan,gluten;milk;,vegetables-fruit,no", "allergens ''")]
    [InlineData("ui,uien,onion,onions,keto,,vegetables-fruit,no", "diet 'keto'")]
    [InlineData("ui,uien,onion,onions,vegan,,greengrocer,no", "section 'greengrocer'")]
    [InlineData("ui,uien,onion,onions,vegan,,vegetables-fruit,maybe", "staple is 'maybe'")]
    [InlineData("ui,uien,onion,onions,vegan,vegan,,vegetables-fruit,no", "9 fields")]
    [InlineData(",uien,onion,onions,vegan,,vegetables-fruit,no", "name_nl is empty")]
    [InlineData("\"ui, rood\",,red onion,,vegan,,vegetables-fruit,no", "holds a quote")]
    public void Parse_BadValue_NamesTheLineAndTheValue(string row, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => IngredientSeed.Parse(Header + row + "\n", "test.csv"));

        Assert.StartsWith("test.csv, line 2:", exception.Message, StringComparison.Ordinal);
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_GoodRow_ReadsEveryColumn()
    {
        var row = Assert.Single(IngredientSeed.Parse(Header + "pindakaas,,peanut butter,,vegan,peanuts;soybeans,breakfast-spreads,yes\r\n", "test.csv"));

        Assert.Equal(new IngredientSeedRow("pindakaas", null, "peanut butter", null, Lib.Ingredients.DietLevel.Vegan,
            Lib.Ingredients.Allergens.Peanuts | Lib.Ingredients.Allergens.Soybeans, Lib.Ingredients.SupermarketSection.BreakfastSpreads, true), row);
    }
}
