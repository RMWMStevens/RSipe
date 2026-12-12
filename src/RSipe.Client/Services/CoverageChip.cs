namespace RSipe.Client.Services;

/// <summary>An ingredient of a recipe or variation: the name the ingredient list shows for it, and whether a step names it.</summary>
public sealed record CoverageChip(string Name, bool Named);
