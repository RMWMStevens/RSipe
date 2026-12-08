namespace RSipe.DAL.Entities;

/// <summary>
/// A member of RSipe, as the author of recipes. The login feature adds the account columns.
/// </summary>
public sealed class User
{
    public const int DisplayNameMax = 80;

    public int Id { get; set; }

    /// <summary>Empty for a member who left: the row stays, and the app shows "former member".</summary>
    public string DisplayName { get; set; } = "";
}
