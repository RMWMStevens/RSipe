using RSipe.DAL.Seed;

namespace RSipe.App.Tests;

public sealed class IngredientSeedTests
{
    // Read throws on an unknown diet, allergen, section or staple value, and on an empty name.
    private static readonly IReadOnlyList<IngredientSeedRow> Rows = IngredientSeed.Read(IngredientSeed.First);

    [Fact]
    public void Read_HasAbout200Rows()
    {
        Assert.InRange(Rows.Count, 180, 230);
    }

    [Fact]
    public void Read_NoTwoRowsShareANormalizedName()
    {
        Assert.Empty(Rows.GroupBy(row => row.NameNlNormalized, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key));
        Assert.Empty(Rows.GroupBy(row => row.NameEnNormalized, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key));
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
            Assert.InRange(row.NameNl.Length, 1, Lib.Recipes.RecipeRules.IngredientNameMax);
            Assert.InRange(row.NameEn.Length, 1, Lib.Recipes.RecipeRules.IngredientNameMax);
            Assert.Equal(row.NameNl.Trim(), row.NameNl);
            Assert.Equal(row.NameEn.Trim(), row.NameEn);
        });
    }

    [Theory]
    [InlineData("vegan,vegetarian")]
    [InlineData("almonds")]
    [InlineData("")]
    public void Parse_UnknownValue_NamesTheLine(string allergens)
    {
        var csv = "name_nl,plural_nl,name_en,plural_en,diet,allergens,section,staple\n" +
            $"ui,uien,onion,onions,vegan,{allergens},vegetables-fruit,maybe\n";

        var exception = Assert.Throws<InvalidDataException>(() => IngredientSeed.Parse(csv, "test.csv"));

        Assert.StartsWith("test.csv, line 2:", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_QuotedFieldWithComma_IsOneField()
    {
        var csv = "name_nl,plural_nl,name_en,plural_en,diet,allergens,section,staple\r\n" +
            "\"peper, zwart\",,\"pepper, black\",,vegan,,soups-sauces-herbs-oil,yes\r\n";

        var row = Assert.Single(IngredientSeed.Parse(csv, "test.csv"));

        Assert.Equal("peper, zwart", row.NameNl);
        Assert.Equal("pepper, black", row.NameEn);
        Assert.True(row.IsStaple);
    }
}
