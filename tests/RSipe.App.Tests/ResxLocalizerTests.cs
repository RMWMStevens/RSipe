using System.Globalization;
using RSipe.App.Tests.Support;
using RSipe.Client.Resources;
using RSipe.Client.Scanning;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>
/// The app's own localizer (Services/ResxLocalizer.cs) reads every key of every resource class
/// from its .resx, in English and in Dutch, formats numbers in the culture, and gives an unknown
/// key back as itself (docs/features/languages.md).
/// </summary>
public sealed class ResxLocalizerTests
{
    private static T InCulture<T>(string culture, Func<T> run)
    {
        var beforeCulture = CultureInfo.CurrentCulture;
        var beforeUICulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        try
        {
            return run();
        }
        finally
        {
            CultureInfo.CurrentCulture = beforeCulture;
            CultureInfo.CurrentUICulture = beforeUICulture;
        }
    }

    private static void EveryKeyGivesTheResxText<T>(string folder) where T : class
    {
        var localizer = new ResxLocalizer<T>();
        foreach (var (culture, file) in new[] { ("en", $"{typeof(T).Name}.resx"), ("nl", $"{typeof(T).Name}.nl.resx") })
        {
            var texts = ResourceTexts.Read(file, folder);
            InCulture(culture, () =>
            {
                foreach (var (key, text) in texts)
                {
                    Assert.Equal(text, localizer[key].Value);
                }
                return 0;
            });
        }
    }

    [Fact]
    public void EveryKey_GivesTheResxText_InEnglishAndDutch()
    {
        EveryKeyGivesTheResxText<Strings>("Resources");
        EveryKeyGivesTheResxText<CookedStrings>("Resources");
        EveryKeyGivesTheResxText<FoodStrings>("Resources");
        EveryKeyGivesTheResxText<ImportStrings>("Resources");
        EveryKeyGivesTheResxText<IngredientStrings>("Resources");
        EveryKeyGivesTheResxText<NoteStrings>("Resources");
        EveryKeyGivesTheResxText<OffersStrings>("Resources");
        EveryKeyGivesTheResxText<RatingStrings>("Resources");
        EveryKeyGivesTheResxText<StatisticsStrings>("Resources");
        EveryKeyGivesTheResxText<WeekStrings>("Resources");
        EveryKeyGivesTheResxText<ScanStrings>("Scanning");
    }

    [Fact]
    public void ANumberInAText_FollowsTheCulture()
    {
        var localizer = new ResxLocalizer<Strings>();

        Assert.Equal("1.5 people", InCulture("en", () => localizer["EatingCount", 1.5].Value));
        Assert.Equal("1,5 personen", InCulture("nl", () => localizer["EatingCount", 1.5].Value));
    }

    [Fact]
    public void AnUnknownKey_GivesTheKeyItself()
    {
        var localizer = new ResxLocalizer<Strings>();

        var text = InCulture("en", () => localizer["NoSuchKey"]);

        Assert.Equal("NoSuchKey", text.Value);
        Assert.True(text.ResourceNotFound);
    }

    [Fact]
    public void GetAllStrings_Throws_NothingInTheAppReadsEveryString()
    {
        var localizer = new ResxLocalizer<Strings>();

        Assert.Throws<NotSupportedException>(() => localizer.GetAllStrings(includeParentCultures: true));
    }
}
