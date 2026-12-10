using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeQueryTests
{
    [Fact]
    public void Empty_IsNotActive_AndHasNoQueryString()
    {
        Assert.False(RecipeQuery.Empty.IsActive);
        Assert.Equal(0, RecipeQuery.Empty.FilterCount);
        Assert.Equal("", RecipeQuery.Empty.ToQueryString());
    }

    [Fact]
    public void ToQueryString_ThenTryParse_KeepsEveryField()
    {
        var query = new RecipeQuery("kip curry & zo", false, 7, RecipeTypes.Dinner | RecipeTypes.Lunch, 30, [3, 4], [9], true);

        var text = query.ToQueryString();
        var values = System.Web.HttpUtility.ParseQueryString(text);
        var parsed = RecipeQuery.TryParse(values["q"], values["by"], values["types"], values["ready"], values["with"], values["without"], values["fits"], out var read, out var error);

        Assert.True(parsed, error);
        Assert.Equal("kip curry & zo", read.Text);
        Assert.Equal(7, read.CookId);
        Assert.False(read.Mine);
        Assert.Equal(RecipeTypes.Dinner | RecipeTypes.Lunch, read.Types);
        Assert.Equal(30, read.ReadyMax);
        Assert.Equal([3, 4], read.With);
        Assert.Equal([9], read.Without);
        Assert.True(read.Fits);
    }

    [Fact]
    public void Fits_IsOneFilter_AndIsFitsOneInTheQueryString()
    {
        var query = RecipeQuery.Empty with { Fits = true };

        Assert.Equal(1, query.FilterCount);
        Assert.True(query.IsActive);
        Assert.Equal("?fits=1", query.ToQueryString());
    }

    [Theory]
    [InlineData("0", false)]
    [InlineData("1", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void TryParse_Fits_IsOnOnlyForOne(string? fits, bool expected)
    {
        Assert.True(RecipeQuery.TryParse(null, null, null, null, null, null, fits, out var query, out _));
        Assert.Equal(expected, query.Fits);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("true")]
    [InlineData("-1")]
    public void TryParse_FitsThatIsNot0Or1_FailsWithAReasonThatHasNoValue(string fits)
    {
        Assert.False(RecipeQuery.TryParse(null, null, null, null, null, null, fits, out _, out var error));
        Assert.DoesNotContain(fits, error, StringComparison.Ordinal);
    }

    [Fact]
    public void ToQueryString_Mine_IsByMine()
    {
        Assert.Equal("?by=mine", (RecipeQuery.Empty with { Mine = true }).ToQueryString());
    }

    [Fact]
    public void Words_AreNormalized_AndWithoutRepeats()
    {
        var query = RecipeQuery.Empty with { Text = "  Crème   BRÛLÉE creme " };

        Assert.Equal(["creme", "brulee"], query.Words);
    }

    [Theory]
    [InlineData("kip, curry")]
    [InlineData("kip,curry")]
    [InlineData("kip ,curry")]
    [InlineData("kip; curry")]
    [InlineData("kip-curry")]
    [InlineData("kip/curry")]
    [InlineData("kip & curry")]
    [InlineData("(kip) curry!")]
    [InlineData("\"kip\" 'curry'")]
    [InlineData("\u201Ckip\u201D \u2018curry\u2019")]
    [InlineData("...kip curry?")]
    [InlineData("kip.curry")]
    public void Words_PunctuationDoesNotBelongToAWord(string text)
    {
        var query = RecipeQuery.Empty with { Text = text };

        Assert.Equal(["kip", "curry"], query.Words);
    }

    [Theory]
    [InlineData("KIP   curry")]
    [InlineData("kip\tcurry")]
    [InlineData("kip\r\ncurry")]
    [InlineData("kip\u00A0curry")]
    [InlineData("kip\u3000curry")]
    [InlineData("\u00A0 kip curry \t")]
    [InlineData("ki\u200Bp curry")]
    [InlineData("kip cu\u00ADrry")]
    [InlineData("kip \uFEFFcurry")]
    public void Words_OtherSpacingAndInvisibleCharacters_AreIgnored(string text)
    {
        var query = RecipeQuery.Empty with { Text = text };

        Assert.Equal(["kip", "curry"], query.Words);
    }

    [Theory]
    [InlineData("Crème", "creme")]
    [InlineData("Cre\u0300me", "creme")]
    [InlineData("CRE\u0301ME", "creme")]
    [InlineData("jalapen\u0303o", "jalapeno")]
    [InlineData("crème, BRU\u0302LÉE!", "creme brulee")]
    public void Words_AccentsInEitherForm_AreFolded(string text, string expected)
    {
        var query = RecipeQuery.Empty with { Text = text };

        Assert.Equal(expected.Split(' '), query.Words);
    }

    [Theory]
    [InlineData("100%", "100")]
    [InlineData("o'neill", "o neill")]
    [InlineData("1.5 kip", "1 5 kip")]
    [InlineData("über_kip", "uber kip")]
    public void Words_InsideAWord_PunctuationEndsTheWord(string text, string expected)
    {
        var query = RecipeQuery.Empty with { Text = text };

        Assert.Equal(expected.Split(' '), query.Words);
    }

    [Theory]
    [InlineData("\u0915\u093F\u0924\u093E\u092C", "\u0915\u093F\u0924\u093E\u092C")]
    [InlineData("\u0915\u093F\u0924\u093E\u092C, \u0915\u093F", "\u0915\u093F\u0924\u093E\u092C \u0915\u093F")]
    [InlineData("\U00020000\U00020001", "\U00020000\U00020001")]
    [InlineData("pizza \U0001F355 kip", "pizza kip")]
    public void Words_LettersOfOtherScripts_StayWhole(string text, string expected)
    {
        var query = RecipeQuery.Empty with { Text = text };

        Assert.Equal(expected.Split(' '), query.Words);
    }

    [Fact]
    public void Words_AKeycapEmoji_EndsTheWord()
    {
        // "1" + variation selector + keycap mark: the digit is a word, the emoji parts are not part of it.
        Assert.Equal(["1", "eieren"], (RecipeQuery.Empty with { Text = "1\uFE0F\u20E3 eieren" }).Words);
        Assert.Equal(["cafe"], (RecipeQuery.Empty with { Text = "café\uFE0F" }).Words);
    }

    [Fact]
    public void Words_AKeycapMarkWithoutAVariationSelector_EndsTheWord()
    {
        Assert.Equal(["1", "eieren"], (RecipeQuery.Empty with { Text = "1\u20E3 eieren" }).Words);
    }

    [Fact]
    public void Words_OnlyAnEmoji_IsNoSearch()
    {
        Assert.Empty((RecipeQuery.Empty with { Text = "\U0001F355" }).Words);
    }

    [Fact]
    public void Words_RepeatsAfterCleaningAreOne()
    {
        var query = RecipeQuery.Empty with { Text = "Kip, kip; KIP-kip" };

        Assert.Equal(["kip"], query.Words);
    }

    [Fact]
    public void Words_StopAtTheLimit()
    {
        var query = RecipeQuery.Empty with { Text = "aa bb cc dd ee ff gg hh ii jj kk ll" };

        Assert.Equal(["aa", "bb", "cc", "dd", "ee", "ff", "gg", "hh", "ii", "jj"], query.Words);
    }

    [Fact]
    public void Words_StopAtTheLimit_AlsoWhenPunctuationSeparatesThem()
    {
        var query = RecipeQuery.Empty with { Text = "aa,bb,cc,dd,ee,ff,gg,hh,ii,jj,kk,ll" };

        Assert.Equal(["aa", "bb", "cc", "dd", "ee", "ff", "gg", "hh", "ii", "jj"], query.Words);
    }

    [Theory]
    [InlineData("")]
    [InlineData("k")]
    [InlineData("  k  ")]
    [InlineData("k.")]
    [InlineData("(k)")]
    [InlineData("%%")]
    [InlineData("\U00020000")]
    [InlineData("\u0915\u093F")]
    [InlineData("...")]
    [InlineData("- , ;")]
    [InlineData("\u200B\u200B")]
    public void Words_UnderTwoLettersOrDigits_AreNone(string text)
    {
        var query = RecipeQuery.Empty with { Text = text };

        Assert.Empty(query.Words);
        Assert.False(query.IsActive);
    }

    [Fact]
    public void FilterCount_CountsEveryChip()
    {
        var query = new RecipeQuery("kip", true, null, RecipeTypes.Dinner | RecipeTypes.Lunch, 30, [1], [2, 3], true);

        // Whose, two types, the time, one to have, two to leave out, the food rules. The text is not a filter.
        Assert.Equal(8, query.FilterCount);
        Assert.True(query.IsActive);
    }

    [Theory]
    [InlineData(null, null, null, null, null, null)]
    [InlineData("", "", "", "", "", "")]
    [InlineData("soep", "mine", "1", "1", "5", "6")]
    [InlineData("soep", "12", "511", "10080", "1,2,3,4,5,6,7,8,9,10", "11")]
    public void TryParse_ValidValues_Succeed(string? text, string? by, string? types, string? ready, string? with, string? without)
    {
        Assert.True(RecipeQuery.TryParse(text, by, types, ready, with, without, null, out _, out var error), error);
    }

    [Theory]
    [InlineData("a", "abc", null, null, null, null)]
    [InlineData("a", "0", null, null, null, null)]
    [InlineData("a", null, "0", null, null, null)]
    [InlineData("a", null, "512", null, null, null)]
    [InlineData("a", null, "-1", null, null, null)]
    [InlineData("a", null, null, "0", null, null)]
    [InlineData("a", null, null, "10081", null, null)]
    [InlineData("a", null, null, null, "1,a", null)]
    [InlineData("a", null, null, null, null, "0")]
    [InlineData("a", null, null, null, "1,2,3,4,5,6,7,8,9,10,11", null)]
    [InlineData("a", null, null, null, null, "1,2,3,4,5,6,7,8,9,10,11")]
    public void TryParse_BadValues_FailWithAReason(string? text, string? by, string? types, string? ready, string? with, string? without)
    {
        Assert.False(RecipeQuery.TryParse(text, by, types, ready, with, without, null, out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryParse_TextOverTheLimit_Fails_AndTheReasonHasNoText()
    {
        var text = new string('x', RecipeQuery.TextMax + 1);

        Assert.False(RecipeQuery.TryParse(text, null, null, null, null, null, null, out _, out var error));
        Assert.DoesNotContain("xxx", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_RepeatedIds_AreKeptOnce()
    {
        Assert.True(RecipeQuery.TryParse(null, null, null, null, "4,4,5", null, null, out var query, out _));
        Assert.Equal([4, 5], query.With);
    }
}
