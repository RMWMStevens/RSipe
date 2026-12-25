using System.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeListTextTests
{
    private static readonly DateTime Listed = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    // The ticks of Listed, as a record holds them.
    private static readonly string ListedTicks = Listed.Ticks.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public void EncodeDecode_KeepsEveryField()
    {
        RecipeSummary[] recipes =
        [
            new(7, "Chicken satay with rice", RecipeTypes.Dinner, 40, "Test cook", false, true, ListedAt: Listed),
            new(3, "Lentil soup", RecipeTypes.Dinner | RecipeTypes.Lunch, null, null, true, true, ListedAt: Listed.AddDays(1), Views: 12, LastOpenedAt: Listed.AddDays(2), PinnedAt: Listed.AddDays(3), Seasons: RecipeSeasons.Winter | RecipeSeasons.NewYearsEve, RatingAverage: 4.3, RatingCount: 7),
            new(2, "Banana bread", RecipeTypes.Baking, 75, "Other cook", false, false, ListedAt: Listed.AddMinutes(1), Views: 1),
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
        var decoded = RecipeListText.Decode(RecipeListText.Encode([new(1, "a\u001Eb\u001Fc", RecipeTypes.None, null, "x\ny", false, false, ListedAt: Listed)]));

        Assert.Equal("a b c", Assert.Single(decoded!).Name);
        Assert.Equal("x y", decoded![0].AuthorName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(RecipeListText.SignedOut)]
    [InlineData("v0")]
    [InlineData("v7\u001E1\u001Fname")]
    // A record whose id is not a number, whose draft flag is not 0 or 1.
    [InlineData("v9\u001Ex\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F2\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    // A listed time that is missing or no number, a negative view count, a last opening or a pin time that is no number.
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001Fx\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F-1\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001Fx\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001Fx\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    // A language that is not nl, en or empty.
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001Fde\u001Fnaam\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    // A dish photo size that is no number or is negative.
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001Fphoto\u001Fx\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001Fphoto\u001F4\u001F-1\u001F0\u001F\u001F0\u001F0\u001F0\u001F0")]
    // Seasons that are no number, a rating average or a count that is no number.
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001Fx\u001F\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001Fx\u001F0\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001Fx\u001F0\u001F0\u001F0")]
    // A style, a spice level or a source that is no number.
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001Fx\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001Fx\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001Fx")]
    // The copy a device kept before the photo field, before the sort fields, and before the language: no cache, so the start reads the fresh list.
    [InlineData("v1\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0")]
    [InlineData("v2\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F")]
    // The copy of the app that listed every recipe on the start screen, the start screen's set before the language, and before the dish photo: valid records, but not read.
    [InlineData("v3\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F")]
    [InlineData("v4\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F")]
    [InlineData("v5\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F")]
    // Before the season, before the rating, and before the style.
    [InlineData("v6\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0")]
    [InlineData("v7\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0")]
    [InlineData("v8\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0")]
    // A record with too few or too many fields.
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0")]
    [InlineData("v9\u001E1\u001Fname\u001F1\u001F\u001F\u001F0\u001F0\u001F\u001F1\u001F0\u001F\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F0\u001F\u001F0\u001F0\u001F0\u001F0\u001F0")]
    public void Decode_OtherText_ReturnsNull(string? text)
    {
        Assert.Null(RecipeListText.Decode(text));
    }

    [Fact]
    public void EncodeDecode_KeepsTheLanguageAndTheTranslatedName()
    {
        RecipeSummary[] recipes =
        [
            new(1, "Chicken satay", RecipeTypes.Dinner, null, "Cook", false, true, ListedAt: Listed, Language: "en", TranslatedName: "Kip saté"),
            new(2, "Erwtensoep", RecipeTypes.Dinner, null, "Cook", false, true, ListedAt: Listed, Language: "nl"),
            new(3, "Schnitzel", RecipeTypes.Dinner, null, "Cook", false, true, ListedAt: Listed),
        ];

        var decoded = RecipeListText.Decode(RecipeListText.Encode(recipes));

        Assert.Equal(recipes, decoded);
    }

    [Fact]
    public void Decode_ARecord_ReadsTheTimesTheViewsTheSeasonsTheRatingTheStyleTheSpiceAndTheSource()
    {
        var text = $"v9\u001E4\u001FSoup\u001F1\u001F\u001F\u001F0\u001F1\u001F\u001F{ListedTicks}\u001F5\u001F{ListedTicks}\u001F\u001F\u001F\u001F\u001F0\u001F0\u001F66\u001F4.3\u001F7\u001F1\u001F2\u001F1";

        var recipe = Assert.Single(RecipeListText.Decode(text)!);

        Assert.Equal(Listed, recipe.ListedAt);
        Assert.Equal(5, recipe.Views);
        Assert.Equal(Listed, recipe.LastOpenedAt);
        Assert.Null(recipe.PinnedAt);
        Assert.False(recipe.IsPinned);
        Assert.Equal(RecipeSeasons.Summer | RecipeSeasons.Christmas, recipe.Seasons);
        Assert.Equal(4.3, recipe.RatingAverage);
        Assert.Equal(7, recipe.RatingCount);
        Assert.Equal(RecipeStyle.Easy, recipe.Style);
        Assert.Equal(RecipeSpice.Mild, recipe.Spice);
        Assert.Equal(SourceKind.Website, recipe.SourceKind);
    }

    [Fact]
    public void EncodeDecode_KeepsTheDishPhotoNameAndSize_AndNoPhotoIsNullAndZero()
    {
        RecipeSummary[] recipes =
        [
            new(1, "With photo", RecipeTypes.Dinner, null, "Cook", false, true, PhotoName: "boxbox", ListedAt: Listed, DishPhotoName: "dishdish", DishPhotoWidth: 1600, DishPhotoHeight: 1200),
            new(2, "Without", RecipeTypes.Dinner, null, "Cook", false, true, ListedAt: Listed),
        ];

        var decoded = RecipeListText.Decode(RecipeListText.Encode(recipes));

        Assert.Equal(recipes, decoded);
        Assert.Null(decoded![1].DishPhotoName);
        Assert.Equal(0, decoded[1].DishPhotoWidth);
    }

    [Fact]
    public void EncodeDecode_KeepsThePhotoName_AndAnEmptyNameBecomesNull()
    {
        RecipeSummary[] recipes =
        [
            new(1, "With photo", RecipeTypes.Dinner, null, "Cook", false, true, PhotoName: "abcdefghijklmnopqrstuv", ListedAt: Listed),
            new(2, "Without", RecipeTypes.Dinner, null, "Cook", false, true, ListedAt: Listed),
        ];

        var decoded = RecipeListText.Decode(RecipeListText.Encode(recipes));

        Assert.Equal("abcdefghijklmnopqrstuv", decoded![0].PhotoName);
        Assert.Null(decoded[1].PhotoName);
    }
}
