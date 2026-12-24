namespace RSipe.Lib.Recipes;

/// <summary>A search word the typo rule corrects, and the known words it corrects to, both as the reader sees them.</summary>
public sealed record SearchCorrection(string Typed, IReadOnlyList<string> Words);
