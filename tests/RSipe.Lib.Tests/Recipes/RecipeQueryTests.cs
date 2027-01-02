using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeQueryTests
{
    // TryParse without the spice, style, rating, source, diet, allergen and last cooked filters.
    private static bool TryParse(string? text, string? by, string? types, string? ready, string? with, string? without, string? fits, string? readyMin, string? status, string? seasons, out RecipeQuery query, out string? error) =>
        RecipeQuery.TryParse(text, by, types, ready, with, without, fits, readyMin, status, seasons, null, null, null, null, null, null, null, out query, out error);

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
        var query = new RecipeQuery("kip curry & zo", false, 7, RecipeTypes.Dinner | RecipeTypes.Lunch, 30, [3, 4], [9], true, 15, Seasons: RecipeSeasons.Summer | RecipeSeasons.Christmas);

        var text = query.ToQueryString();
        var values = System.Web.HttpUtility.ParseQueryString(text);
        var parsed = TryParse(values["q"], values["by"], values["types"], values["ready"], values["with"], values["without"], values["fits"], values["readymin"], values["status"], values["seasons"], out var read, out var error);

        Assert.True(parsed, error);
        Assert.Equal("kip curry & zo", read.Text);
        Assert.Equal(7, read.CookId);
        Assert.False(read.Mine);
        Assert.Equal(RecipeTypes.Dinner | RecipeTypes.Lunch, read.Types);
        Assert.Equal(30, read.ReadyMax);
        Assert.Equal(15, read.ReadyMin);
        Assert.Equal([3, 4], read.With);
        Assert.Equal([9], read.Without);
        Assert.True(read.Fits);
        Assert.Equal(RecipeSeasons.Summer | RecipeSeasons.Christmas, read.Seasons);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("256")]
    [InlineData("summer")]
    public void TryParse_UnknownSeasons_AreRefused(string seasons)
    {
        Assert.False(TryParse(null, null, null, null, null, null, null, null, null, seasons, out _, out var error));
        Assert.StartsWith("seasons ", error, StringComparison.Ordinal);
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
        Assert.True(TryParse(null, null, null, null, null, null, fits, null, null, null, out var query, out _));
        Assert.Equal(expected, query.Fits);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("true")]
    [InlineData("-1")]
    public void TryParse_FitsThatIsNot0Or1_FailsWithAReasonThatHasNoValue(string fits)
    {
        Assert.False(TryParse(null, null, null, null, null, null, fits, null, null, null, out _, out var error));
        Assert.DoesNotContain(fits, error, StringComparison.Ordinal);
    }

    [Fact]
    public void ToQueryString_Mine_IsByMine()
    {
        Assert.Equal("?by=mine", (RecipeQuery.Empty with { Mine = true }).ToQueryString());
    }

    [Theory]
    [InlineData(RecipeScope.Home, "?by=home")]
    [InlineData(RecipeScope.Others, "?by=others")]
    [InlineData(RecipeScope.All, "")]
    public void ToQueryString_ThenTryParse_KeepsTheScope(RecipeScope scope, string expected)
    {
        var query = RecipeQuery.Empty with { Scope = scope };

        Assert.Equal(expected, query.ToQueryString());
        var values = System.Web.HttpUtility.ParseQueryString(expected);
        Assert.True(TryParse(null, values["by"], null, null, null, null, null, null, null, null, out var read, out var error), error);
        Assert.Equal(scope, read.Scope);
        Assert.False(read.Mine);
        Assert.Null(read.CookId);
    }

    [Fact]
    public void FilterCount_HomeScope_IsZero_AndTheQueryIsNotActive()
    {
        Assert.Equal(0, RecipeQuery.Home.FilterCount);
        Assert.False(RecipeQuery.Home.IsActive);
        Assert.Equal("?by=home", RecipeQuery.Home.ToQueryString());
        Assert.Equal("?by=others", RecipeQuery.Others.ToQueryString());
    }

    [Fact]
    public void ToQueryString_OthersWithACook_IsByTheCook()
    {
        // The server reads a member id as that cook's published recipes, so the Find page's "One cook" needs no second value.
        Assert.Equal("?by=7", (RecipeQuery.Others with { CookId = 7 }).ToQueryString());
    }

    [Fact]
    public void TryParse_ByNotAKnownWord_FailsWithAReason()
    {
        Assert.False(TryParse(null, "everyone", null, null, null, null, null, null, null, null, out _, out var error));
        Assert.Contains("home", error, StringComparison.Ordinal);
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
        var query = new RecipeQuery("kip", true, null, RecipeTypes.Dinner | RecipeTypes.Lunch, 30, [1], [2, 3], true, 15, Seasons: RecipeSeasons.Summer | RecipeSeasons.Christmas);

        // Whose, two types, the time range (one filter), one to have, two to leave out, the food rules, two seasons. The text is not a filter.
        Assert.Equal(10, query.FilterCount);
        Assert.True(query.IsActive);
    }

    [Fact]
    public void MoreFilterCount_ExcludesOnlyTheWideSidebarFilters()
    {
        var query = RecipeQuery.Empty with
        {
            CookId = 4,
            Types = RecipeTypes.Dinner | RecipeTypes.Lunch,
            ReadyMin = 15,
            ReadyMax = 30,
            Diet = DietLevel.Fish,
            RatingMin = 3,
            Sources = [SourceKind.Own, SourceKind.Website],
            WithoutAllergens = Allergens.Gluten,
        };

        Assert.Equal(9, query.FilterCount);
        Assert.Equal(4, query.SidebarFilterCount);
        Assert.Equal(5, query.MoreFilterCount);
        Assert.Equal(0, (RecipeQuery.Empty with { Types = RecipeTypes.Dinner, ReadyMax = 30, Diet = DietLevel.Vegan }).MoreFilterCount);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(15, null)]
    [InlineData(15, 30)]
    public void FilterCount_ReadyRange_IsOne(int? shortest, int? longest)
    {
        var query = RecipeQuery.Empty with { ReadyMin = shortest, ReadyMax = longest };

        Assert.Equal(1, query.FilterCount);
        Assert.True(query.IsActive);
    }

    [Theory]
    [InlineData(15, null, "?readymin=15")]
    [InlineData(null, 45, "?ready=45")]
    [InlineData(15, 45, "?ready=45&readymin=15")]
    public void ToQueryString_ReadyRange_HasReadyAndReadyMin(int? shortest, int? longest, string expected)
    {
        Assert.Equal(expected, (RecipeQuery.Empty with { ReadyMin = shortest, ReadyMax = longest }).ToQueryString());
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData("15", "45")]
    [InlineData("45", "45")]
    [InlineData("10080", "10080")]
    public void TryParse_ReadyMinNotOverReady_Succeeds(string readyMin, string ready)
    {
        Assert.True(TryParse(null, null, null, ready, null, null, null, readyMin, null, null, out var query, out var error), error);
        Assert.Equal(int.Parse(readyMin, System.Globalization.CultureInfo.InvariantCulture), query.ReadyMin);
    }

    [Theory]
    [InlineData("0", null)]
    [InlineData("10081", null)]
    [InlineData("soon", null)]
    [InlineData("-5", null)]
    [InlineData("46", "45")]
    public void TryParse_BadReadyMin_FailsWithAReasonThatNamesTheParameter(string readyMin, string? ready)
    {
        Assert.False(TryParse(null, null, null, ready, null, null, null, readyMin, null, null, out _, out var error));
        Assert.StartsWith("readymin ", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_BadReadyMin_ReasonHasNoValue()
    {
        Assert.False(TryParse(null, null, null, null, null, null, null, "soonish", null, null, out _, out var error));
        Assert.DoesNotContain("soonish", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_WithoutReadyMin_IsTheListAsBefore()
    {
        Assert.True(TryParse(null, null, null, "30", null, null, null, null, null, null, out var query, out _));
        Assert.Null(query.ReadyMin);
        Assert.Equal(30, query.ReadyMax);
    }

    [Theory]
    [InlineData(null, null, null, null, null, null)]
    [InlineData("", "", "", "", "", "")]
    [InlineData("soep", "mine", "1", "1", "5", "6")]
    [InlineData("soep", "12", "511", "10080", "1,2,3,4,5,6,7,8,9,10", "11")]
    public void TryParse_ValidValues_Succeed(string? text, string? by, string? types, string? ready, string? with, string? without)
    {
        Assert.True(TryParse(text, by, types, ready, with, without, null, null, null, null, out _, out var error), error);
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
        Assert.False(TryParse(text, by, types, ready, with, without, null, null, null, null, out _, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void TryParse_TextOverTheLimit_Fails_AndTheReasonHasNoText()
    {
        var text = new string('x', RecipeQuery.TextMax + 1);

        Assert.False(TryParse(text, null, null, null, null, null, null, null, null, null, out _, out var error));
        Assert.DoesNotContain("xxx", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(RecipeStatus.Draft, "?status=draft")]
    [InlineData(RecipeStatus.Published, "?status=published")]
    public void Status_IsOneFilter_AndGoesThroughTheQueryString(RecipeStatus status, string expected)
    {
        var query = RecipeQuery.Empty with { Status = status };

        Assert.Equal(1, query.FilterCount);
        Assert.Equal(expected, query.ToQueryString());
        Assert.True(TryParse(null, null, null, null, null, null, null, null, expected["?status=".Length..], null, out var parsed, out var error), error);
        Assert.Equal(status, parsed.Status);
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("any")]
    [InlineData("1")]
    public void TryParse_AnotherStatus_Fails_AndNamesIt(string status)
    {
        Assert.False(TryParse(null, null, null, null, null, null, null, null, status, null, out _, out var error));
        Assert.Contains("status", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_RepeatedIds_AreKeptOnce()
    {
        Assert.True(TryParse(null, null, null, null, "4,4,5", null, null, null, null, null, out var query, out _));
        Assert.Equal([4, 5], query.With);
    }

    [Fact]
    public void ToQueryString_ThenTryParse_KeepsTheNewFilters()
    {
        var query = RecipeQuery.Empty with
        {
            SpiceMax = RecipeSpice.Medium,
            Style = RecipeStyle.Fancy,
            RatingMin = 4,
            Sources = [SourceKind.Own, SourceKind.Product],
        };

        var text = query.ToQueryString();
        var values = System.Web.HttpUtility.ParseQueryString(text);
        Assert.True(RecipeQuery.TryParse(values["q"], values["by"], values["types"], values["ready"], values["with"], values["without"],
            values["fits"], values["readymin"], values["status"], values["seasons"], values["spice"], values["style"], values["rating"], values["source"],
            values["diet"], values["allergens"], values["cooked"], out var read, out var error), error);

        Assert.Equal(RecipeSpice.Medium, read.SpiceMax);
        Assert.Equal(RecipeStyle.Fancy, read.Style);
        Assert.Equal(4, read.RatingMin);
        Assert.Equal([SourceKind.Own, SourceKind.Product], read.Sources);
        Assert.Equal("?spice=3&style=2&rating=4&source=0,2", text);
    }

    [Fact]
    public void FilterCount_CountsTheNewFilters_AndEachSource()
    {
        var query = RecipeQuery.Empty with
        {
            SpiceMax = RecipeSpice.Mild,
            Style = RecipeStyle.Easy,
            RatingMin = 3,
            Sources = [SourceKind.Own, SourceKind.Website],
        };

        Assert.Equal(5, query.FilterCount);
        Assert.True(query.IsActive);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("5")]
    [InlineData("hot")]
    public void TryParse_AnotherSpice_Fails_AndNamesIt(string spice)
    {
        Assert.False(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, spice, null, null, null, null, null, null, out _, out var error));
        Assert.Contains("spice", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ToQueryString_ThenTryParse_KeepsTheDietAndTheAllergens()
    {
        var query = RecipeQuery.Empty with { Diet = DietLevel.Fish, WithoutAllergens = Allergens.Gluten | Allergens.Milk };

        var text = query.ToQueryString();
        var values = System.Web.HttpUtility.ParseQueryString(text);
        Assert.True(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, null, null, null, null,
            values["diet"], values["allergens"], null, out var read, out var error), error);

        Assert.Equal((DietLevel?)DietLevel.Fish, read.Diet);
        Assert.Equal(Allergens.Gluten | Allergens.Milk, read.WithoutAllergens);
        // The diet and each allergen is one filter.
        Assert.Equal(3, read.FilterCount);
        Assert.StartsWith("?diet=3&allergens=", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0", null)]
    [InlineData("4", null)]
    [InlineData("vegan", null)]
    [InlineData(null, "0")]
    [InlineData(null, "16384")]
    [InlineData(null, "-1")]
    [InlineData(null, "milk")]
    public void TryParse_AnotherDietOrAllergens_Fails_AndNamesIt(string? diet, string? allergens)
    {
        Assert.False(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, null, null, null, null, diet, allergens, null, out _, out var error));
        Assert.Contains(diet is null ? "allergens" : "diet", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("3")]
    public void TryParse_AnotherStyle_Fails_AndNamesIt(string style)
    {
        Assert.False(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, null, style, null, null, null, null, null, out _, out var error));
        Assert.Contains("style", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("5")]
    public void TryParse_AnotherRating_Fails_AndNamesIt(string rating)
    {
        Assert.False(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, null, null, rating, null, null, null, null, out _, out var error));
        Assert.Contains("rating", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("1,,2")]
    public void TryParse_AnotherSource_Fails_AndNamesIt(string source)
    {
        Assert.False(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, null, null, null, source, null, null, null, out _, out var error));
        Assert.Contains("source", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(LastCooked.NotInFourWeeks, "?cooked=1")]
    [InlineData(LastCooked.Never, "?cooked=2")]
    public void ToQueryString_ThenTryParse_KeepsLastCooked_AsOneFilter(LastCooked pick, string expected)
    {
        var text = (RecipeQuery.Empty with { LastCooked = pick }).ToQueryString();

        Assert.Equal(expected, text);
        Assert.True(RecipeQuery.TryParse(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null,
            System.Web.HttpUtility.ParseQueryString(text)["cooked"], out var read, out var error), error);
        Assert.Equal(pick, read.LastCooked);
        Assert.Equal(1, read.FilterCount);
    }
}
