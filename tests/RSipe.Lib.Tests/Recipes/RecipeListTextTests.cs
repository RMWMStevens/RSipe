using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeListTextTests
{
    [Fact]
    public void EncodeDecode_KeepsEveryField()
    {
        RecipeSummary[] recipes =
        [
            new(7, "Chicken satay with rice", RecipeTypes.Dinner, 40, "Test cook", false, true),
            new(3, "Lentil soup", RecipeTypes.Dinner | RecipeTypes.Lunch, null, null, true, true),
            new(2, "Banana bread", RecipeTypes.Baking, 75, "Other cook", false, false),
        ];

        var decoded = RecipeListText.Decode(RecipeListText.Encode(recipes));

        Assert.Equal(recipes, decoded);
    }

    [Fact]
    public void EncodeDecode_EmptyList_StaysEmpty()
    {
        var decoded = RecipeListText.Decode(RecipeListText.Encode([]));

        Assert.NotNull(decoded);
        Assert.Empty(decoded);
    }

    [Fact]
    public void Encode_ControlCharacterInName_BecomesSpace()
    {
        var decoded = RecipeListText.Decode(RecipeListText.Encode([new(1, "a\u001Eb\u001Fc", RecipeTypes.None, null, "x\ny", false, false)]));

        Assert.Equal("a b c", Assert.Single(decoded!).Name);
        Assert.Equal("x y", decoded![0].AuthorName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(RecipeListText.SignedOut)]
    [InlineData("v0")]
    [InlineData("v1\u001E1\u001Fname")]
    [InlineData("v1\u001Ex\u001Fname\u001F1\u001F\u001F\u001F0\u001F0")]
    [InlineData("v1\u001E1\u001Fname\u001F1\u001F\u001F\u001F2\u001F0")]
    public void Decode_OtherText_ReturnsNull(string? text)
    {
        Assert.Null(RecipeListText.Decode(text));
    }
}
