using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>The rules of a note on a recipe, for the server and the form.</summary>
public static class PersonalNoteRules
{
    /// <summary>The longest note, in characters.</summary>
    public const int TextMax = 2000;

    /// <summary>The field a broken rule names.</summary>
    public const string Field = "text";

    /// <summary>Returns the note as it is stored: without invisible characters, with one kind of line break, trimmed.</summary>
    public static PersonalNoteSave Clean(PersonalNoteSave save) =>
        save with { Text = (InvisibleText.Remove(save.Text) ?? "").ReplaceLineEndings("\n").Trim() };

    /// <summary>
    /// Returns the broken rules of a cleaned note. A shared note holds no link, email address or phone number, as a recipe
    /// does not: other members read it. A private note may.
    /// </summary>
    public static IReadOnlyList<RuleError> Check(PersonalNoteSave save)
    {
        if (string.IsNullOrEmpty(save.Text))
            return [new(Field, RecipeRule.Required)];

        if (save.Text.Length > TextMax)
            return [new(Field, RecipeRule.TooLong)];

        return save.ForGroups && RecipeRules.ContactError(Field, save.Text) is { } error ? [error] : [];
    }

    /// <summary>
    /// Returns one number for the notes a member reads on a recipe, 0 for none. It differs after a note is added, saved,
    /// hidden or deleted, which changes neither the recipe's version nor its content stamp: the list sends it, and the
    /// device compares it with its copy.
    /// </summary>
    public static long Stamp(IEnumerable<PersonalNote>? notes) => Stamp(notes?.Select(note => note.UpdatedAt));

    /// <summary>The same, from the times of the notes' last saves.</summary>
    public static long Stamp(IEnumerable<DateTime>? saved)
    {
        var stamp = 0L;
        foreach (var time in saved ?? [])
        {
            stamp = unchecked(stamp + time.Ticks);
        }

        return stamp;
    }
}
