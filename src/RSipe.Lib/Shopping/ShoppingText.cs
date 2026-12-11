using System.Globalization;
using System.Text;

namespace RSipe.Lib.Shopping;

/// <summary>
/// The shopping list as plain text, for the copy the app keeps on the device. Reading it needs no JSON
/// (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then the ingredient ids of the moved staples separated by commas
/// (empty for none), then one record per recipe. Records are separated by the ASCII record separator
/// (U+001E), the recipe id and the servings by the unit separator (U+001F). The servings are a whole number, or
/// a half with a full stop (<c>12.5</c> for half a batch of 25): an older release skips that record.
/// </remarks>
public static class ShoppingText
{
    private const char RecordSeparator = '\u001E';
    private const char FieldSeparator = '\u001F';
    private const string Version = "v1";

    public static string Encode(ShoppingList list)
    {
        var text = new StringBuilder(Version)
            .Append(RecordSeparator)
            .AppendJoin(',', list.MovedStaples.Select(Number));
        foreach (var pick in list.Picks)
        {
            text.Append(RecordSeparator)
                .Append(Number(pick.RecipeId)).Append(FieldSeparator)
                .Append(pick.Servings.ToString("0.##", CultureInfo.InvariantCulture));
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
        if (fields.Length != 2 || !TryNumber(fields[0], out var recipeId)
            || !decimal.TryParse(fields[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var servings))
        {
            return false;
        }

        pick = new ShoppingPick(recipeId, servings);
        return true;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool TryNumber(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
