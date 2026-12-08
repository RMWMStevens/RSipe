namespace RSipe.Lib.Accounts;

/// <summary>A member on the People page. <see cref="LastActiveAt"/> is in UTC.</summary>
public sealed record PersonSummary(int Id, string Name, string? Email, UserRole Role, DateTime? LastActiveAt);
