namespace RSipe.Lib.Recipes;

/// <summary>A search word the typo rule corrects, normalized as <c>TextNormalizer</c> writes it, and the known words it corrects to, as the reader sees them.</summary>
public sealed record SearchCorrection(string Typed, IReadOnlyList<string> Words);
