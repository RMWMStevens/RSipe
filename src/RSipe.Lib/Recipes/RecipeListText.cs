using System.Globalization;
using System.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The recipe list as plain text, for the copy the start screen keeps on the device. Reading it needs
/// no JSON, so the start screen can show it before its first render (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then one record per recipe. Records are separated by the ASCII
/// record separator (U+001E), fields by the unit separator (U+001F): id, name, types as a number,
/// ready-in minutes or empty, author or empty, draft (1 or 0), mine (1 or 0). Names never hold
/// control characters: the rules forbid them, and <see cref="Encode"/> turns any into a space.
/// </remarks>
public static class RecipeListText
{
    private const char RecordSeparator = '\u001E';
    private const char FieldSeparator = '\u001F';
    private const string Version = "v1";

    /// <summary>The text for "no signed-in user", so the next start shows that at once.</summary>
    public const string SignedOut = "v1:signed-out";

    public static string Encode(IReadOnlyList<RecipeSummary> recipes)
    {
        ArgumentNullException.ThrowIfNull(recipes);

        var text = new StringBuilder(Version);
        foreach (var recipe in recipes)
        {
            text.Append(RecordSeparator)
                .Append(recipe.Id.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(Clean(recipe.Name)).Append(FieldSeparator)
                .Append(((int)recipe.Types).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.ReadyInMinutes?.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(Clean(recipe.AuthorName)).Append(FieldSeparator)
                .Append(recipe.IsDraft ? '1' : '0').Append(FieldSeparator)
                .Append(recipe.IsMine ? '1' : '0');
        }

        return text.ToString();
    }

    /// <summary>
    /// Returns the recipes in <paramref name="text"/>, or <see langword="null"/> when it is missing,
    /// <see cref="SignedOut"/>, of another version or damaged.
    /// </summary>
    public static IReadOnlyList<RecipeSummary>? Decode(string? text)
    {
        if (text is null)
            return null;

        var records = text.Split(RecordSeparator);
        if (records[0] != Version)
            return null;

        var recipes = new List<RecipeSummary>(records.Length - 1);
        foreach (var record in records.AsSpan(1))
        {
            var fields = record.Split(FieldSeparator);
            if (fields.Length != 7
                || !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var types)
                || !TryParseOptional(fields[3], out var readyIn)
                || fields[5] is not ("0" or "1")
                || fields[6] is not ("0" or "1"))
            {
                return null;
            }

            recipes.Add(new RecipeSummary(
                id,
                fields[1],
                (RecipeTypes)types,
                readyIn,
                fields[4].Length > 0 ? fields[4] : null,
                fields[5] == "1",
                fields[6] == "1"));
        }

        return recipes;
    }

    private static bool TryParseOptional(string text, out int? value)
    {
        value = null;
        if (text.Length == 0)
            return true;
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            return false;
        value = number;
        return true;
    }

    private static string Clean(string? text) =>
        text is null ? "" : string.Create(text.Length, text, (span, source) =>
        {
            for (var index = 0; index < source.Length; index++)
                span[index] = char.IsControl(source[index]) ? ' ' : source[index];
        });
}
