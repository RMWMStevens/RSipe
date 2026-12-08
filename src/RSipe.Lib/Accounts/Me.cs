namespace RSipe.Lib.Accounts;

/// <summary>Who is signed in.</summary>
public sealed record Me(int Id, string Name, string? Email, UserRole Role);
