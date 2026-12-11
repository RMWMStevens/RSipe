using System.Globalization;
using System.Text;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Cooking;

/// <summary>
/// The kept places as plain text, for the copy the app keeps on the device. Reading it needs no JSON
/// (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then one record per recipe. Records are separated by the ASCII record
/// separator (U+001E), fields by the unit separator (U+001F): recipe id, recipe version, saved at in
/// milliseconds since 1 January 1970 UTC, servings (a whole number, or a half with a full stop: <c>12.5</c> for half a batch of 25), the screen (<c>I</c> for the ingredients, <c>O</c> for
/// the overview, <c>S</c> and the step's number for a step; the overview also has the number of the step the
/// cook was on, 0 for none), the ticked ingredient positions, separated by commas, and the variation's
/// number (0 for the recipe as written, negative for a variation another member added). Version <c>v1</c> has no variation field and reads as variation 0.
/// A later version of the text can add fields, such as ticked steps, and still read this one.
/// </remarks>
public static class CookingText
{
    private const char RecordSeparator = '\u001E';
    private const char FieldSeparator = '\u001F';
    private const string Version = "v2";
    private const string VersionWithoutVariation = "v1";

    public static string Encode(IEnumerable<CookingPlace> places)
    {
        var text = new StringBuilder(Version);
        foreach (var place in places)
        {
            text.Append(RecordSeparator)
                .Append(Number(place.RecipeId)).Append(FieldSeparator)
                .Append(Number(place.Version)).Append(FieldSeparator)
                .Append(Number(place.SavedAt.ToUnixTimeMilliseconds())).Append(FieldSeparator)
                .Append(ServingsText(place.Servings)).Append(FieldSeparator)
                .Append(place.Screen.Kind switch
                {
                    CookingScreenKind.Ingredients => "I",
                    CookingScreenKind.Overview => $"O{Number(place.Screen.Step)}",
                    _ => $"S{Number(place.Screen.Step)}",
                }).Append(FieldSeparator)
                .AppendJoin(',', place.Ticked.Select(position => Number(position))).Append(FieldSeparator)
                .Append(Number(place.Variation));
        }

        return text.ToString();
    }

    /// <summary>
    /// Returns the places in <paramref name="text"/> that are not older than <see cref="CookingPlaces.KeepFor"/>
    /// at <paramref name="now"/>. Missing text, text of another version and a damaged record give no place for
    /// that record: one bad record never takes the others along.
    /// </summary>
    public static IReadOnlyList<CookingPlace> Decode(string? text, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var records = text.Split(RecordSeparator);
        if (records[0] != Version && records[0] != VersionWithoutVariation)
            return [];

        var hasVariation = records[0] == Version;
        var places = new List<CookingPlace>();
        foreach (var record in records.AsSpan(1))
        {
            if (TryDecode(record, hasVariation, out var place) && CookingPlaces.IsFresh(place, now))
            {
                places.Add(place);
            }
        }

        return places;
    }

    private static bool TryDecode(string record, bool hasVariation, out CookingPlace place)
    {
        place = null!;
        var fields = record.Split(FieldSeparator);
        if (fields.Length < (hasVariation ? 7 : 6)
            || !TryNumber(fields[0], out var recipeId) || recipeId is < 1 or > int.MaxValue
            || !TryNumber(fields[1], out var version) || version > int.MaxValue
            || !TryNumber(fields[2], out var milliseconds) || milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()
            || !TryServings(fields[3], out var servings)
            || !TryScreen(fields[4], out var screen)
            || !TryTicks(fields[5], out var ticked))
        {
            return false;
        }

        var variation = 0L;
        if (hasVariation && !RecipeVariations.TryParseNumber(fields[6], out variation))
            return false;

        place = new CookingPlace((int)recipeId, (int)version, DateTimeOffset.FromUnixTimeMilliseconds(milliseconds), servings, screen, ticked, (int)variation);
        return true;
    }

    private static bool TryScreen(string text, out CookingScreen screen)
    {
        screen = default;
        switch (text)
        {
            case "I":
                screen = CookingScreen.Ingredients;
                return true;
            case ['O', ..] when TryNumber(text[1..], out var current) && current <= RecipeRules.StepsMax:
                screen = CookingScreen.Overview((int)current);
                return true;
            case ['S', ..] when TryNumber(text[1..], out var step) && step is >= 1 and <= RecipeRules.StepsMax:
                screen = CookingScreen.ForStep((int)step);
                return true;
            default:
                return false;
        }
    }

    // The most lines a cook sees: the recipe's, plus the most a variation adds.
    private const int LinesMax = RecipeRules.IngredientsMax + RecipeRules.VariationChangesMax;

    // Ascending, no repeats, each a position in a list of at most LinesMax lines.
    private static bool TryTicks(string text, out int[] ticked)
    {
        ticked = [];
        if (text.Length == 0)
            return true;

        var parts = text.Split(',');
        var list = new int[parts.Length];
        for (var index = 0; index < parts.Length; index++)
        {
            if (!TryNumber(parts[index], out var position) || position >= LinesMax
                || (index > 0 && position <= list[index - 1]))
            {
                return false;
            }

            list[index] = (int)position;
        }

        ticked = list;
        return true;
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    // A whole number as before ("50"); a half of a batch with a full stop ("12.5"). An older release skips such a record.
    private static string ServingsText(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    // From half a serving (half a batch of 1 piece) up to the yield limit.
    private static bool TryServings(string text, out decimal servings) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out servings)
        && servings is >= Servings.HalfBatch and <= RecipeRules.YieldMax;

    private static bool TryNumber(string text, out long value) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
