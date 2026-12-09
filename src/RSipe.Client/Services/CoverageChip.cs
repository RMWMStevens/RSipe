namespace RSipe.Client.Services;

/// <summary>An ingredient in the bar above the steps: the name it shows and a tap inserts, and whether a step names it.</summary>
public sealed record CoverageChip(string Name, bool Named);
