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
        timers.Start(new TimerKey(7, 3), "Chicken satay with rice", 12, Noon);
        timers.Start(new TimerKey(7, 4), "Chicken satay with rice", 10, Noon);
        timers.Start(new TimerKey(2, 1), "Lentil soup", 45, Noon);
        timers.Pause(new TimerKey(7, 4), Noon.AddMinutes(4));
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
    public void EncodeDecode_NoTimers_StaysEmpty() =>
        Assert.Empty(TimerText.Decode(TimerText.Encode([])));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v2\u001E1\u001F2\u001FR\u001F1\u001F\u001F600\u001F0\u001Fx")]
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
    [InlineData("0", "3", "R", "1000", "", "720", "0")] // recipe id 0
    [InlineData("7", "0", "R", "1000", "", "720", "0")] // step 0
    [InlineData("7", "51", "R", "1000", "", "720", "0")] // more steps than a recipe may have
    [InlineData("7", "3", "X", "1000", "", "720", "0")] // unknown state
    [InlineData("7", "3", "R", "", "", "720", "0")] // running without an end time
    [InlineData("7", "3", "R", "abc", "", "720", "0")] // end time is not a number
    [InlineData("7", "3", "R", "-5", "", "720", "0")] // negative number
    [InlineData("7", "3", "R", "1000", "", "30", "0")] // shorter than a minute
    [InlineData("7", "3", "R", "1000", "", "86401", "0")] // longer than a day
    [InlineData("7", "3", "R", "1000", "", "720", "2")] // alerted is not 0 or 1
    [InlineData("7", "3", "R", "1000", "", "720", "1")] // a running timer is never alerted
    [InlineData("7", "3", "P", "", "", "720", "0")] // paused without a time left
    [InlineData("7", "3", "P", "", "900000", "720", "0")] // more left than its length
    [InlineData("7", "3", "P", "", "0", "720", "0")] // nothing left
    [InlineData("7", "3", "P", "1000", "5000", "720", "0")] // paused with an end time too
    [InlineData("7", "3", "D", "1000", "5000", "720", "1")] // done with a time left
    public void Decode_ImpossibleValues_DropTheRecord(string recipe, string step, string state, string endsAt, string left, string length, string alerted)
    {
        var text = "v1" + Records + string.Join(Fields, recipe, step, state, endsAt, left, length, alerted, "Name");

        Assert.Empty(TimerText.Decode(text));
    }

    [Fact]
    public void Decode_SecondTimerForTheSameStep_IsDropped()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "720", "0", "Name");

        var decoded = TimerText.Decode("v1" + Records + record + Records + record);

        Assert.Single(decoded);
    }

    [Fact]
    public void Encode_ControlCharactersInName_BecomeSpaces()
    {
        var timers = new TimerSet();
        timers.Start(new TimerKey(1, 1), "a\u001Eb\u001Fc\nd", 5, Noon);

        var decoded = TimerText.Decode(TimerText.Encode(timers.Timers));

        Assert.Equal("a b c d", Assert.Single(decoded).RecipeName);
    }

    [Fact]
    public void Decode_VeryLongName_IsCutToTheNameLimit()
    {
        var record = string.Join(Fields, "7", "3", "R", "1000", "", "720", "0", new string('x', 500));

        Assert.Equal(120, Assert.Single(TimerText.Decode("v1" + Records + record)).RecipeName.Length);
    }
}
