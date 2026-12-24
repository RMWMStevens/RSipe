using RSipe.Client.Components;

namespace RSipe.App.Tests;

/// <summary>A recipe's address names a variation by its number: positive for the author's, negative for a contributed one.</summary>
public sealed class RecipeTextVariationTests
{
    [Theory]
    [InlineData("-12", -12)]
    [InlineData("2", 2)]
    [InlineData("0", 0)]
    public void VariationNumber_ANumber_IsRead(string text, int expected)
    {
        Assert.Equal(expected, RecipeText.VariationNumber(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("two")]
    [InlineData("--3")]
    public void VariationNumber_NotANumber_IsNull(string? text)
    {
        Assert.Null(RecipeText.VariationNumber(text));
    }

    [Theory]
    [InlineData("", null, "")]
    [InlineData("", "find", "?from=find")]
    [InlineData("", "offers", "?from=offers")]
    [InlineData("?variation=2", "find", "?variation=2&from=find")]
    [InlineData("?variation=2", null, "?variation=2")]
    public void WithFrom_AddsTheParameterOnlyFromAPage(string query, string? from, string expected)
    {
        Assert.Equal(expected, RecipeText.WithFrom(query, from));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "?variation=2")]
    [InlineData(-12, "?variation=-12")]
    public void VariationQuery_ANumber_NamesTheVariationExceptTheOriginal(int number, string expected)
    {
        Assert.Equal(expected, RecipeText.VariationQuery(number));
    }
}
