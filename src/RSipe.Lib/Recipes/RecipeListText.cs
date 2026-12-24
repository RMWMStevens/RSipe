using System.Globalization;
using System.Text;
using RSipe.Lib.Text;
using static RSipe.Lib.Text.StoredText;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The recipe list as plain text, for the copy the start screen keeps on the device. Reading it needs
/// no JSON, so the start screen can show it before its first render (docs/fast-start.md, rule 3).
/// </summary>
/// <remarks>
/// The text starts with a version, then one record per recipe. Records are separated by the ASCII
/// record separator (U+001E), fields by the unit separator (U+001F): id, name, types as a number,
/// ready-in minutes or empty, author or empty, draft (1 or 0), mine (1 or 0), the name of the photo the
/// card shows or empty, the listed time, the views, the last opening or empty, the pin time or empty (the
/// times as ticks of UTC), the language the recipe is written in (<c>nl</c>, <c>en</c> or empty), the machine translation of its name or empty, then the
/// dish photo's name or empty and its width and height (0 with no photo), the seasons as a number, the rating average
/// with one decimal or empty, the number of ratings, the style as a number, the spice level as a number and the source as a number.
/// Names never hold
/// control characters: the rules forbid them, and <see cref="Encode"/> turns any into a space.
/// </remarks>
public static class RecipeListText
{
    // Another version reads as no list. v3 held every visible recipe, v4 the start screen's recipes, v5 adds the language and the translated name, v6 the dish photo, v7 the seasons, v8 the rating average and the count, v9 the style, the spice level and the source.
    private const string Version = "v9";

    /// <summary>
    /// The text for "no signed-in user", so the next start shows that at once. It holds no list, so
    /// the list's version does not change it.
    /// </summary>
    public const string SignedOut = "v1:signed-out";

    public static string Encode(IReadOnlyList<RecipeSummary> recipes)
    {
        var text = new StringBuilder(Version);
        foreach (var recipe in recipes)
        {
            text.Append(RecordSeparator)
                .Append(recipe.Id.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(TextNormalizer.ReplaceControls(recipe.Name)).Append(FieldSeparator)
                .Append(((int)recipe.Types).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.ReadyInMinutes?.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(TextNormalizer.ReplaceControls(recipe.AuthorName)).Append(FieldSeparator)
                .Append(recipe.IsDraft ? '1' : '0').Append(FieldSeparator)
                .Append(recipe.IsMine ? '1' : '0').Append(FieldSeparator)
                .Append(recipe.PhotoName).Append(FieldSeparator)
                .Append(recipe.ListedAt.Ticks.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.Views.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.LastOpenedAt?.Ticks.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.PinnedAt?.Ticks.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.Language).Append(FieldSeparator)
                .Append(TextNormalizer.ReplaceControls(recipe.TranslatedName)).Append(FieldSeparator)
                .Append(recipe.DishPhotoName).Append(FieldSeparator)
                .Append(recipe.DishPhotoWidth.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.DishPhotoHeight.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(((int)recipe.Seasons).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.RatingAverage?.ToString("0.0", CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(recipe.RatingCount.ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(((int)recipe.Style).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(((int)recipe.Spice).ToString(CultureInfo.InvariantCulture)).Append(FieldSeparator)
                .Append(((int)recipe.SourceKind).ToString(CultureInfo.InvariantCulture));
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
            if (fields.Length != 23
                || fields[12] is not ("" or "nl" or "en")
                || !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var types)
                || !TryParseOptional(fields[3], out var readyIn)
                || fields[5] is not ("0" or "1")
                || fields[6] is not ("0" or "1")
                || !TryParseTime(fields[8], out var listedAt)
                || listedAt is null
                || !int.TryParse(fields[9], NumberStyles.None, CultureInfo.InvariantCulture, out var views)
                || !TryParseTime(fields[10], out var lastOpenedAt)
                || !TryParseTime(fields[11], out var pinnedAt)
                || !int.TryParse(fields[15], NumberStyles.None, CultureInfo.InvariantCulture, out var dishWidth)
                || !int.TryParse(fields[16], NumberStyles.None, CultureInfo.InvariantCulture, out var dishHeight)
                || !int.TryParse(fields[17], NumberStyles.None, CultureInfo.InvariantCulture, out var seasons)
                || !TryParseOptionalDouble(fields[18], out var ratingAverage)
                || !int.TryParse(fields[19], NumberStyles.None, CultureInfo.InvariantCulture, out var ratingCount)
                || !int.TryParse(fields[20], NumberStyles.None, CultureInfo.InvariantCulture, out var style)
                || !int.TryParse(fields[21], NumberStyles.None, CultureInfo.InvariantCulture, out var spice)
                || !int.TryParse(fields[22], NumberStyles.None, CultureInfo.InvariantCulture, out var source))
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
                fields[6] == "1",
                PhotoName: fields[7].Length > 0 ? fields[7] : null,
                ListedAt: listedAt.Value,
                Views: views,
                LastOpenedAt: lastOpenedAt,
                PinnedAt: pinnedAt,
                Language: fields[12].Length > 0 ? fields[12] : null,
                TranslatedName: fields[13].Length > 0 ? fields[13] : null,
                DishPhotoName: fields[14].Length > 0 ? fields[14] : null,
                DishPhotoWidth: dishWidth,
                DishPhotoHeight: dishHeight,
                Seasons: (RecipeSeasons)seasons,
                RatingAverage: ratingAverage,
                RatingCount: ratingCount,
                Style: (RecipeStyle)style,
                Spice: (RecipeSpice)spice,
                SourceKind: (SourceKind)source));
        }

        return recipes;
    }

    // Ticks of a UTC time, or empty for none.
    private static bool TryParseTime(string text, out DateTime? value)
    {
        value = null;
        if (text.Length == 0)
            return true;
        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) || ticks > DateTime.MaxValue.Ticks)
            return false;
        value = new DateTime(ticks, DateTimeKind.Utc);
        return true;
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

    // A rating average with one decimal, or empty for no ratings.
    private static bool TryParseOptionalDouble(string text, out double? value)
    {
        value = null;
        if (text.Length == 0)
            return true;
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
            return false;
        value = number;
        return true;
    }
}
