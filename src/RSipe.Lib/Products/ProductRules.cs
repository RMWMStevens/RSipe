using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.Lib.Products;

/// <summary>The limits of the product calls, for the server and the client.</summary>
public static class ProductRules
{
    /// <summary>The longest shared cooking time, in minutes.</summary>
    public const int MinutesMax = 600;

    /// <summary>The longest product name a member types for a box Open Food Facts does not know.</summary>
    public const int NameMax = 120;

    /// <summary>The most product lookups one member makes in a minute. Open Food Facts allows 100 reads a minute in all.</summary>
    public const int LookupsPerMinute = 20;

    /// <summary>The most calls to Open Food Facts the app makes in a minute, for all members together.</summary>
    public const int SourceCallsPerMinute = 80;

    /// <summary>The most allergens of a product the app keeps, and the longest name of one.</summary>
    public const int AllergensMax = 20;

    public const int AllergenNameMax = 40;

    /// <summary>Returns <see langword="true"/> for 1 to <see cref="MinutesMax"/> minutes.</summary>
    public static bool IsValidMinutes(int minutes) => minutes is >= 1 and <= MinutesMax;

    /// <summary>Returns a typed name as it is stored: without invisible characters, trimmed, or <see langword="null"/> when empty.</summary>
    public static string? StoredName(string? name) => InvisibleText.Remove(name)?.Trim() is { Length: > 0 } text ? text : null;

    /// <summary>Returns the error for a typed name with a link, an email address or a phone number, else <see langword="null"/>.</summary>
    public static RuleError? FindContactInName(string? name) => RecipeRules.ContactError("name", StoredName(name) ?? "");
}
