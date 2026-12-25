using System.Globalization;
using System.Text;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Text.StoredText;

namespace RSipe.Lib.Shopping;

/// <summary>
/// The shopping list as plain text, for the copy the app keeps on the device. Reading it needs no JSON
/// (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then the ingredient ids of the moved staples separated by commas
/// (empty for none), then one record per recipe. Records are separated by the ASCII record separator
/// (U+001E), the fields of a record by the unit separator (U+001F). The servings are a whole number, or
/// a half with a full stop (<c>12.5</c> for half a batch of 25): an older release skips that record.
/// <para>
/// A record has 2 fields for a pick that reads "as the recipe opens" with the swaps on (every record before variations were
/// kept): the recipe id and the servings. Any other pick has 5: the recipe id, the servings, the variation number (empty for
/// "as the recipe opens"), the variation's name (empty unless it is an author's variation) and <c>1</c> when the swaps are off,
/// else <c>0</c>. A pick with a shopping day (<see cref="ShoppingPick.ShoppingDay"/>) has a 6th field: the day as
/// <c>yyyy-MM-dd</c>. An older release skips a record with more fields than it knows, as it does for half a batch. Nothing about
/// the member's food rules or swaps is kept (<see cref="ShoppingPick"/>).
/// </para>
/// </remarks>
public static class ShoppingText
{
    private const string Version = "v1";

    private const string DayFormat = "yyyy-MM-dd";

    public static string Encode(ShoppingList list)
    {
        var text = new StringBuilder(Version)
            .Append(RecordSeparator)
            .AppendJoin(',', list.MovedStaples.Select(Number));
        foreach (var pick in list.Picks)
        {
            text.Append(RecordSeparator)
                .Append(Number(pick.RecipeId)).Append(FieldSeparator)
                .Append(ServingRules.ToStoredText(pick.Servings));
            if (pick.Variation is not null || pick.SwapsOff || pick.ShoppingDay is not null)
            {
                text.Append(FieldSeparator).Append(pick.Variation is { } variation ? Number(variation) : "")
                    .Append(FieldSeparator).Append(Clean(pick.VariationName))
                    .Append(FieldSeparator).Append(pick.SwapsOff ? '1' : '0');
                if (pick.ShoppingDay is { } day)
                {
                    text.Append(FieldSeparator).Append(day.ToString(DayFormat, CultureInfo.InvariantCulture));
                }
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// Returns the list in <paramref name="text"/>: an empty one when the text is missing or of another
    /// version. A damaged record is left out, so one bad record never takes the others along.
    /// </summary>
    public static ShoppingList Decode(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return new ShoppingList();

        var records = text.Split(RecordSeparator);
        if (records[0] != Version || records.Length < 2)
            return new ShoppingList();

        var staples = records[1].Split(',')
            .Select(part => TryNumber(part, out var id) ? id : 0)
            .Where(id => id >= 1);
        var picks = records.Skip(2).Select(record => TryPick(record, out var pick) ? pick : null).OfType<ShoppingPick>();
        return new ShoppingList(picks, staples);
    }

    private static bool TryPick(string record, out ShoppingPick? pick)
    {
        pick = null;
        var fields = record.Split(FieldSeparator);
        if (fields.Length is not (2 or 5 or 6) || !TryRecipeId(fields[0], out var recipeId) || !ServingRules.TryParseStored(fields[1], out var servings))
            return false;

        if (fields.Length == 2)
        {
            pick = new ShoppingPick(recipeId, servings);
            return true;
        }

        int? variation = null;
        if (fields[2].Length > 0)
        {
            if (!RecipeVariations.TryParseNumber(fields[2], out var number))
                return false;

            variation = (int)number;
        }

        if (fields[4] is not ("0" or "1"))
            return false;

        DateOnly? day = null;
        if (fields.Length == 6)
        {
            if (!DateOnly.TryParseExact(fields[5], DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return false;

            day = parsed;
        }

        // Only an author's variation has a name to find it by.
        var name = variation > 0 && fields[3].Length > 0 ? fields[3] : null;
        pick = new ShoppingPick(recipeId, servings, variation, name, fields[4] == "1", day);
        return true;
    }

    // A name never holds the separators; a stray one would split the record.
    private static string Clean(string? name) =>
        name is null ? "" : name.Replace(RecordSeparator, ' ').Replace(FieldSeparator, ' ');

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool TryNumber(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
