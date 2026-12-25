using System.Globalization;
using RSipe.Lib.Globalization;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The recipe words the app and the shared recipe page both write: the types, the seasons, the yield and
/// the amount of a line. Each takes the lookup of the words in the language of the reader (the app's resource files, or the
/// share page's own list) and the culture of its numbers, so the two cannot drift apart.
/// </summary>
public static class RecipeWords
{
    private static readonly CultureInfo DutchNumbers = AppCultures.Dutch();
    private static readonly CultureInfo EnglishNumbers = AppCultures.English();

    /// <summary>"Dinner, Lunch", most common type first.</summary>
    public static string Types(Func<string, string> word, RecipeTypes types) =>
        string.Join(", ", RecipeTypeOrder.Split(types).Select(type => word($"Type{type}")));

    /// <summary>"Summer, Christmas", in the order of <see cref="RecipeSeasonOrder.All"/>.</summary>
    public static string Seasons(Func<string, string> word, RecipeSeasons seasons) =>
        string.Join(", ", RecipeSeasonOrder.Split(seasons).Select(season => word($"Season{season}")));

    /// <summary>The name of a yield unit: "people" or "person", "tins" or "tin".</summary>
    public static string YieldUnitName(Func<string, string> word, YieldUnit unit, int amount) =>
        word($"Yield{unit}{(amount == 1 ? "One" : "")}");

    /// <summary>"4 people", "1 tin", "24 pieces".</summary>
    public static string Yield(Func<string, string> word, CultureInfo culture, int amount, YieldUnit unit) =>
        $"{amount.ToString(culture)} {YieldUnitName(word, unit, amount)}";

    /// <summary>The unit after an amount: "g", "el", "snufjes"; empty for pieces and no unit.</summary>
    public static string UnitAfter(Func<string, string> word, Unit unit, decimal? amount) => unit switch
    {
        Unit.None or Unit.Piece => "",
        Unit.Pinch => word(amount is null or 1 ? "UnitPinch" : "UnitPinches"),
        _ => word($"Unit{unit}"),
    };

    /// <summary>The amount and unit of a line, such as "4½ el", or empty for a line without an amount.</summary>
    public static string Amount(Func<string, string> word, CultureInfo culture, decimal? amount, Unit unit)
    {
        if (amount is not { } value)
            return "";

        var number = AmountText.Format(value, unit, culture);
        var after = UnitAfter(word, unit, value);
        return after.Length == 0 ? number : $"{number} {after}";
    }

    /// <summary>
    /// The same in "nl" or "en", for a line in another language than the app's: the app loads only its own resource file,
    /// so the unit words are here too.
    /// </summary>
    public static string Amount(string language, decimal? amount, Unit unit)
    {
        var dutch = language == RecipeLanguages.Dutch;
        return Amount(key => UnitWord(key, dutch), dutch ? DutchNumbers : EnglishNumbers, amount, unit);
    }

    // The unit keys as the resource files have them; a test holds these words equal to theirs.
    private static string UnitWord(string key, bool dutch) => key switch
    {
        "UnitGram" => "g",
        "UnitKilogram" => "kg",
        "UnitMillilitre" => "ml",
        "UnitLitre" => "l",
        "UnitTablespoon" => dutch ? "el" : "tbsp",
        "UnitTeaspoon" => dutch ? "tl" : "tsp",
        "UnitPinch" => dutch ? "snufje" : "pinch",
        "UnitPinches" => dutch ? "snufjes" : "pinches",
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "A unit without a word: add it to RecipeWords.UnitWord."),
    };
}
