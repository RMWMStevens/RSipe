using RSipe.Lib.Recipes;
using RSipe.Lib.Timers;

namespace RSipe.Lib.Tests.Timers;

public sealed class TimerTextTests
{
    private const char Records = '\u001E';
    private const char Fields = '\u001F';
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static TimerSet SomeTimers()
    {
        var timers = new TimerSet();
        timers.Start(new TimerKey(7, 3, 0), "Chicken satay with rice", 12, Noon);
        timers.Start(new TimerKey(7, 4, 0), "Chicken satay with rice", 10, Noon);
        timers.Start(new TimerKey(2, 1, 0), "Lentil soup", 45, Noon);
        timers.Pause(new TimerKey(7, 4, 0), Noon.AddMinutes(4));
        timers.Settle(Noon.AddMinutes(12));
        return timers;
    }

    [Fact]
    public void EncodeDecode_KeepsEveryStateAndField()
    {
        var timers = SomeTimers();
        Assert.Equal([TimerState.Done, TimerState.Paused, TimerState.Running], timers.Timers.Select(timer => timer.State));

        var decoded = TimerText.Decode(TimerText.Encode(timers.Timers));

        Assert.Equal(timers.Timers, decoded);
    }

    [Fact]
    public void EncodeDecode_ProductTimer_KeepsTheBarcodeAndTheStepTimers()
    {
        var timers = SomeTimers();
        timers.Start(TimerKey.Product("5412345678908"), "Knorr rice", 10, Noon);

        var text = TimerText.Encode(timers.Timers);
        var decoded = TimerText.Decode(text);

        Assert.StartsWith("v3", text, StringComparison.Ordinal);
        Assert.Equal(timers.Timers, decoded);
        Assert.Equal("5412345678908", decoded[^1].Key.Barcode);
    }

    [Fact]
    public void Encode_WithoutProductTimers_StaysV2SoTheReleaseBeforeReadsIt() =>
        Assert.StartsWith("v2", TimerText.Encode(SomeTimers().Timers), StringComparison.Ordinal);

    [Theory]
    [InlineData("0\u001F1\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0\u001F5412345678908", 1)]
    [InlineData("0\u001F1\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0\u001F5412345678901", 0)]
    [InlineData("0\u001F1\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0\u001F123", 0)]
    [InlineData("3\u001F1\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0\u001F5412345678908", 0)]
    [InlineData("0\u001F2\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0\u001F5412345678908", 0)]
    [InlineData("0\u001F1\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0\u001F", 0)]
    public void Decode_V3Record_NeedsAStoredBarcodeForRecipeZero(string record, int expected) =>
        Assert.Equal(expected, TimerText.Decode("v3" + Records + record).Count);

    [Fact]
    public void EncodeDecode_NoTimers_StaysEmpty() =>
        Assert.Empty(TimerText.Decode(TimerText.Encode([])));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v4\u001E1\u001F2\u001FR\u001F1\u001F\u001F0\u001Fx\u001F0")]
    public void Decode_MissingOrOfAnotherVersion_GivesNoTimers(string? text) =>
        Assert.Empty(TimerText.Decode(text));

    [Fact]
    public void Decode_DamagedRecord_IsDroppedAndTheOthersStay()
    {
        var good = TimerText.Encode(SomeTimers().Timers);
        var damaged = good + Records + "x" + Fields + "y" + Records + "1" + Fields + "2";

        var decoded = TimerText.Decode(damaged);

        Assert.Equal(3, decoded.Count);
    }

    [Theory]
    [InlineData("0", "3", "R", "1000", "", "0")] // recipe id 0
    [InlineData("7", "0", "R", "1000", "", "0")] // step 0
    [InlineData("7", "51", "R", "1000", "", "0")] // more steps than a recipe may have
    [InlineData("7", "3", "X", "1000", "", "0")] // unknown state
    [InlineData("7", "3", "R", "", "", "0")] // running without an end time
    [InlineData("7", "3", "R", "abc", "", "0")] // end time is not a number
    [InlineData("7", "3", "R", "-5", "", "0")] // negative number
    [InlineData("7", "3", "R", "1000", "", "2")] // alerted is not 0 or 1
    [InlineData("7", "3", "R", "1000", "", "1")] // a running timer is never alerted
    [InlineData("7", "3", "P", "", "", "0")] // paused without a time left
    [InlineData("7", "3", "P", "", "86400001", "0")] // more left than the longest step, a day
    [InlineData("7", "3", "P", "", "0", "0")] // nothing left
    [InlineData("7", "3", "P", "1000", "5000", "0")] // paused with an end time too
    [InlineData("7", "3", "D", "1000", "5000", "1")] // done with a time left
    public void Decode_ImpossibleValues_DropTheRecord(string recipe, string step, string state, string endsAt, string left, string alerted)
    {
        var text = "v1" + Records + string.Join(Fields, recipe, step, state, endsAt, left, alerted, "Name");

        Assert.Empty(TimerText.Decode(text));
    }

    [Fact]
    public void Decode_SecondTimerForTheSameStep_IsDropped()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "0", "Name");

        var decoded = TimerText.Decode("v1" + Records + record + Records + record);

        Assert.Single(decoded);
    }

    [Fact]
    public void Encode_ControlCharactersInName_BecomeSpaces()
    {
        var timers = new TimerSet();
        timers.Start(new TimerKey(1, 1, 0), "a\u001Eb\u001Fc\nd", 5, Noon);

        var decoded = TimerText.Decode(TimerText.Encode(timers.Timers));

        Assert.Equal("a b c d", Assert.Single(decoded).RecipeName);
    }

    [Fact]
    public void Decode_VeryLongName_IsCutToTheLongestNameATimerHas()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "0", new string('x', 500));

        // A recipe's name (120 at most), then the variation's in brackets.
        Assert.Equal(RecipeRules.NameMax + RecipeRules.VariationNameMax + 3, Assert.Single(TimerText.Decode("v1" + Records + record)).RecipeName.Length);
    }

    [Fact]
    public void Decode_TheLongestNameATimerHas_IsKeptWhole()
    {
        var name = $"{new string('r', RecipeRules.NameMax)} ({new string('v', RecipeRules.VariationNameMax)})";
        var timers = new TimerSet();
        timers.Start(new TimerKey(7, 3, 1), name, 12, Noon);

        Assert.Equal(name, Assert.Single(TimerText.Decode(TimerText.Encode(timers.Timers))).RecipeName);
    }

    [Fact]
    public void EncodeDecode_KeepsTheVariationOfEachTimer()
    {
        var timers = new TimerSet();
        timers.Start(new TimerKey(7, 3, 0), "Chicken satay", 12, Noon);
        timers.Start(new TimerKey(7, 3, 2), "Chicken satay (Vegan)", 12, Noon);

        var decoded = TimerText.Decode(TimerText.Encode(timers.Timers));

        Assert.Equal([0, 2], decoded.Select(timer => timer.Key.Variation));
        Assert.Equal(timers.Timers, decoded);
    }

    [Fact]
    public void Decode_TextOfBeforeVariations_ReadsAsTheOriginal()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "0", "Name");

        var timer = Assert.Single(TimerText.Decode("v1" + Records + record));

        Assert.Equal(new TimerKey(7, 3, 0), timer.Key);
        Assert.Equal(0, timer.Key.Variation);
    }

    [Theory]
    [InlineData("11")] // past the limit of variations
    [InlineData("-2147483648")]
    [InlineData("x")]
    [InlineData("")]
    public void Decode_ImpossibleVariation_DropsTheRecord(string variation)
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "0", "Name", variation);

        Assert.Empty(TimerText.Decode("v2" + Records + record));
    }

    [Fact]
    public void Decode_ContributedVariation_KeepsItsNegativeNumber()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "0", "Name", "-12");

        Assert.Equal(-12, Assert.Single(TimerText.Decode("v2" + Records + record)).Key.Variation);
    }

    [Fact]
    public void Decode_VersionOneRecordInVersionTwoText_IsDropped()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "0", "Name");

        Assert.Empty(TimerText.Decode("v2" + Records + record));
    }
}
