using RSipe.Lib.Cooking;

namespace RSipe.Lib.Tests.Cooking;

public sealed class CookingTextTests
{
    private const char Records = '\u001E';
    private const char Fields = '\u001F';
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static CookingPlace Place(int recipeId, CookingScreen screen, DateTimeOffset? savedAt = null, int version = 3, params int[] ticked) =>
        new(recipeId, version, savedAt ?? Noon, 6, screen, ticked, 0);

    private static void AssertSame(CookingPlace expected, CookingPlace actual)
    {
        Assert.Equal(expected.RecipeId, actual.RecipeId);
        Assert.Equal(expected.Version, actual.Version);
        Assert.Equal(expected.SavedAt, actual.SavedAt);
        Assert.Equal(expected.Servings, actual.Servings);
        Assert.Equal(expected.Screen, actual.Screen);
        Assert.Equal(expected.Ticked, actual.Ticked);
    }

    [Fact]
    public void EncodeDecode_KeepsEveryScreenAndField()
    {
        CookingPlace[] places =
        [
            Place(7, CookingScreen.Ingredients, ticked: [0, 2, 9]),
            Place(8, CookingScreen.ForStep(4), Noon.AddMinutes(-5), version: 0),
            Place(9, CookingScreen.Overview(5), Noon.AddHours(-3), ticked: [1]),
            Place(10, CookingScreen.Overview()),
        ];

        var decoded = CookingText.Decode(CookingText.Encode(places), Noon);

        Assert.Equal(places.Length, decoded.Count);
        for (var index = 0; index < places.Length; index++)
        {
            AssertSame(places[index], decoded[index]);
        }
    }

    [Fact]
    public void EncodeDecode_ATickOnTheLastLineOfAVariationThatAddsLines_IsKept()
    {
        var places = new[] { Place(7, CookingScreen.Ingredients, ticked: [3, 129]) };

        var decoded = CookingText.Decode(CookingText.Encode(places), Noon);

        Assert.Equal([3, 129], Assert.Single(decoded).Ticked);
    }

    [Fact]
    public void EncodeDecode_NoPlaces_StaysEmpty() =>
        Assert.Empty(CookingText.Decode(CookingText.Encode([]), Noon));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v3")]
    [InlineData("v0")]
    public void Decode_MissingOrOtherVersion_GivesNoPlaces(string? text) =>
        Assert.Empty(CookingText.Decode(text, Noon));

    [Fact]
    public void Decode_ReadsAVersionTwoTextWithMoreFields()
    {
        // A later version of the text may add fields at the end: this version still reads the place.
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "4", "S2", "0,1", "2", "future");

        var place = Assert.Single(CookingText.Decode($"v2{Records}{record}", Noon));

        Assert.Equal(CookingScreen.ForStep(2), place.Screen);
        Assert.Equal(2, place.Variation);
    }

    [Fact]
    public void Decode_ADamagedRecord_IsDroppedAndTheOthersStay()
    {
        var good = CookingText.Encode([Place(7, CookingScreen.ForStep(2))]);
        var text = good + Records + "not a place" + Records + string.Join(Fields, "x", "3", "1", "4", "I", "");

        var decoded = CookingText.Decode(text, Noon);

        Assert.Equal(7, Assert.Single(decoded).RecipeId);
    }

    [Theory]
    [InlineData("0", "3", "4", "I", "")]          // recipe 0
    [InlineData("7", "-1", "4", "I", "")]         // negative version
    [InlineData("7", "3", "0", "I", "")]          // no servings
    [InlineData("7", "3", "1001", "I", "")]       // too many servings
    [InlineData("7", "3", "4", "S0", "")]         // step 0
    [InlineData("7", "3", "4", "S51", "")]        // past the step limit
    [InlineData("7", "3", "4", "Sx", "")]         // not a number
    [InlineData("7", "3", "4", "O51", "")]        // overview of a step past the limit
    [InlineData("7", "3", "4", "X", "")]          // unknown screen
    [InlineData("7", "3", "4", "I", "2,1")]       // ticks not ascending
    [InlineData("7", "3", "4", "I", "1,1")]       // a tick twice
    [InlineData("7", "3", "4", "I", "130")]       // past the most lines a variation shows (100 and 30 added)
    [InlineData("7", "3", "4", "I", "a")]         // not a number
    [InlineData("7", "3", "4", "I", "1,")]        // empty tick
    public void Decode_OutOfRangeField_DropsTheRecord(string recipeId, string version, string servings, string screen, string ticks)
    {
        var record = string.Join(Fields, recipeId, version, Noon.ToUnixTimeMilliseconds(), servings, screen, ticks);

        Assert.Empty(CookingText.Decode($"v1{Records}{record}", Noon));
    }

    [Fact]
    public void Decode_APlaceOlderThan24Hours_IsDropped()
    {
        var text = CookingText.Encode(
        [
            Place(1, CookingScreen.Ingredients, Noon.AddHours(-24)),
            Place(2, CookingScreen.Ingredients, Noon.AddHours(-24).AddSeconds(-1)),
        ]);

        var decoded = CookingText.Decode(text, Noon);

        Assert.Equal(1, Assert.Single(decoded).RecipeId);
    }

    [Fact]
    public void EncodeDecode_KeepsTheVariation()
    {
        var place = Place(7, CookingScreen.ForStep(2)) with { Variation = 3 };

        var decoded = Assert.Single(CookingText.Decode(CookingText.Encode([place]), Noon));

        Assert.Equal(3, decoded.Variation);
    }

    [Fact]
    public void Decode_RecordOfBeforeVariations_ReadsAsTheOriginal()
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "4", "S2", "0,1");

        var place = Assert.Single(CookingText.Decode($"v1{Records}{record}", Noon));

        Assert.Equal(0, place.Variation);
    }

    [Theory]
    [InlineData("11")] // past the limit of variations
    [InlineData("-2147483648")]
    [InlineData("x")]
    [InlineData("")]
    public void Decode_ImpossibleVariation_DropsTheRecord(string variation)
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "4", "S2", "0,1", variation);

        Assert.Empty(CookingText.Decode($"v2{Records}{record}", Noon));
    }

    [Fact]
    public void Decode_ContributedVariation_KeepsItsNegativeNumber()
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "4", "S2", "0,1", "-12");

        Assert.Equal(-12, Assert.Single(CookingText.Decode($"v2{Records}{record}", Noon)).Variation);
    }

    [Fact]
    public void Decode_VersionTwoRecordWithoutTheVariation_IsDropped()
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "4", "S2", "0,1");

        Assert.Empty(CookingText.Decode($"v2{Records}{record}", Noon));
    }

    [Fact]
    public void Decode_VersionOneRecordWithAnExtraField_ReadsAsTheOriginal()
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "4", "S2", "0,1", "5");

        Assert.Equal(0, Assert.Single(CookingText.Decode($"v1{Records}{record}", Noon)).Variation);
    }

    [Fact]
    public void EncodeDecode_HalfABatch_KeepsTheHalfWithAFullStop()
    {
        var place = Place(7, CookingScreen.Ingredients) with { Servings = 12.5m };

        var text = CookingText.Encode([place]);

        Assert.Contains($"{Fields}12.5{Fields}", text, StringComparison.Ordinal);
        AssertSame(place, Assert.Single(CookingText.Decode(text, Noon)));
    }

    [Fact]
    public void Encode_WholeServings_HaveNoDecimalPart()
    {
        var text = CookingText.Encode([Place(7, CookingScreen.Ingredients) with { Servings = 50m }]);

        Assert.Contains($"{Fields}50{Fields}", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Decode_AnOldRecordOffTheBatchValues_StaysAsKept()
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), "26", "I", "", "0");

        Assert.Equal(26m, Assert.Single(CookingText.Decode($"v2{Records}{record}", Noon)).Servings);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.4")]
    [InlineData("1001")]
    [InlineData("-5")]
    [InlineData("1e2")]
    [InlineData("x")]
    public void Decode_ServingsUnreadableOrOutOfRange_DropsTheRecord(string servings)
    {
        var record = string.Join(Fields, "7", "3", Noon.ToUnixTimeMilliseconds(), servings, "I", "", "0");

        Assert.Empty(CookingText.Decode($"v2{Records}{record}", Noon));
    }

    [Fact]
    public void Encode_StartsWithTheVersion() =>
        Assert.StartsWith("v2", CookingText.Encode([Place(7, CookingScreen.Ingredients)]), StringComparison.Ordinal);
}
