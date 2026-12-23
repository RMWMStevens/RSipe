namespace RSipe.Lib.Recipes;

/// <summary>One person the caller can mark as having eaten a recipe, for the Cooked sheet.</summary>
/// <param name="Id">The member's id; the caller is in the list too.</param>
/// <param name="Name">The display name; empty for a member who left.</param>
/// <param name="Keeps">Whether the member's "Remember what I ate" switch is on. When it is off, nobody can mark them.</param>
public sealed record CookedPerson(int Id, string Name, bool Keeps);
