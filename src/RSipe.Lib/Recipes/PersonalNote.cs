namespace RSipe.Lib.Recipes;

/// <summary>A member's note on a published recipe, as one reader gets it (<c>docs/features/personal-notes.md</c>).</summary>
/// <param name="By">The writer's name, or <see langword="null"/> for the reader's own note.</param>
/// <param name="Text">The note, with its line breaks.</param>
/// <param name="ForGroups">True when the members of the writer's groups read it too.</param>
/// <param name="UpdatedAt">The last save: <see cref="PersonalNoteRules.Stamp"/> is made of it.</param>
public sealed record PersonalNote(string? By, string Text, bool ForGroups, DateTime UpdatedAt);
