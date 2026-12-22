namespace RSipe.Lib.Recipes;

/// <summary>What a member sends to save their note on a recipe.</summary>
/// <param name="Text">The note.</param>
/// <param name="ForGroups">True to share it with the members of the member's groups.</param>
public sealed record PersonalNoteSave(string? Text, bool ForGroups = false);
