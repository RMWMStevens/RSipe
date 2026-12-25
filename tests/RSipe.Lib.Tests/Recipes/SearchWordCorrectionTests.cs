using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class SearchWordCorrectionTests
{
    private static readonly string[] Known = ["spaghetti", "tomato", "listen", "curry"];

    [Fact]
    public void Of_AWordAKnownWordHolds_IsNeverChanged()
    {
        Assert.Empty(SearchWordCorrection.Of(["spaghetti"], Known));
        Assert.Empty(SearchWordCorrection.Of(["spag"], Known));
        Assert.Empty(SearchWordCorrection.Of(["ghetti"], Known));
    }

    [Fact]
    public void Of_AWordUnderFourLetters_IsNeverChanged()
    {
        Assert.Empty(SearchWordCorrection.Of(["zzz"], Known));
    }

    [Fact]
    public void Of_OneSlipFromFourToSevenLetters_CorrectsToTheNearestWord()
    {
        var correction = Assert.Single(SearchWordCorrection.Of(["tomaato"], Known));

        Assert.Equal("tomaato", correction.Typed);
        Assert.Equal(["tomato"], correction.Words);
    }

    [Fact]
    public void Of_TwoSlipsFromFourToSevenLetters_FindsNothing()
    {
        // Two substitutions from every start of "spaghetti".
        Assert.Empty(SearchWordCorrection.Of(["xyaghet"], ["spaghetti"]));
    }

    [Fact]
    public void Of_TwoSlipsFromEightLetters_Corrects()
    {
        var correction = Assert.Single(SearchWordCorrection.Of(["xpaghettx"], ["spaghetti"]));

        Assert.Equal(["spaghetti"], correction.Words);
    }

    [Fact]
    public void Of_ASwappedLetter_CountsAsOneSlip()
    {
        var correction = Assert.Single(SearchWordCorrection.Of(["litsen"], Known));

        Assert.Equal(["listen"], correction.Words);
    }

    [Fact]
    public void Of_OnlyTheNearestWords_Count()
    {
        var correction = Assert.Single(SearchWordCorrection.Of(["spagetti"], ["spaghetti", "spaghettoni", "pasta"]));

        Assert.Equal(["spaghetti"], correction.Words);
    }

    [Fact]
    public void Of_ATie_GivesAtMostThreeWordsAlphabetically()
    {
        var correction = Assert.Single(SearchWordCorrection.Of(["abcy"], ["abcd", "abce", "abcf", "abcg", "abch"]));

        Assert.Equal(["abcd", "abce", "abcf"], correction.Words);
    }

    [Fact]
    public void Of_NothingNear_GivesNoCorrection()
    {
        Assert.Empty(SearchWordCorrection.Of(["zzzzzz"], Known));
    }

    [Fact]
    public void Of_EachWord_IsJudgedOnItsOwn()
    {
        var corrections = SearchWordCorrection.Of(["spagetti", "curry"], Known);

        var correction = Assert.Single(corrections);
        Assert.Equal("spagetti", correction.Typed);
    }

    [Fact]
    public void Of_TheKnownWordMayGoOnPastTheTypedWord()
    {
        // "courgtte" is not part of "courgette", but one inserted letter makes its start.
        var correction = Assert.Single(SearchWordCorrection.Of(["courgtte"], ["courgette"]));

        Assert.Equal(["courgette"], correction.Words);
    }
}
