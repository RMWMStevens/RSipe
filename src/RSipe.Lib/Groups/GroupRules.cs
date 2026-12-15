using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Groups;

/// <summary>What a group may be called, for the server and the client.</summary>
public static class GroupRules
{
    public const int NameMax = 60;

    /// <summary>Returns the name without its invisible characters and the spaces around it.</summary>
    public static string Clean(string? name) => (InvisibleText.Remove(name) ?? "").Trim();

    /// <summary>
    /// Returns the rule the cleaned name breaks, on the field <c>name</c>, or <see langword="null"/>: 1 to
    /// <see cref="NameMax"/> characters on one line, with no link, email address or phone number. The server's and
    /// the client's one check of a group name.
    /// </summary>
    public static RuleError? CheckName(string? name)
    {
        var clean = Clean(name);
        if (clean.Length == 0)
            return new("name", RecipeRule.Required);
        if (clean.Length > NameMax)
            return new("name", RecipeRule.TooLong);

        return clean.Any(char.IsControl)
            ? new("name", RecipeRule.ControlCharacters)
            : RecipeRules.ContactError("name", clean);
    }
}
