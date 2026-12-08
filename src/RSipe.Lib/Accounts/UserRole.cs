namespace RSipe.Lib.Accounts;

/// <summary>What a member may do. Stored as its number, so keep the numbers.</summary>
public enum UserRole
{
    Member = 0,

    /// <summary>Also invites people and removes members.</summary>
    Admin = 1,
}
