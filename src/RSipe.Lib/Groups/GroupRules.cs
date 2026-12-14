namespace RSipe.Lib.Groups;

/// <summary>What a group may be called, for the server and the client.</summary>
public static class GroupRules
{
    public const int NameMax = 60;

    /// <summary>Returns the name without the spaces around it.</summary>
    public static string Clean(string? name) => (name ?? "").Trim();

    /// <summary>Returns whether the cleaned name has 1 to <see cref="NameMax"/> characters.</summary>
    public static bool IsValidName(string? name) => Clean(name) is { Length: > 0 and <= NameMax };
}
