namespace RSipe.Client.Services;

/// <summary>A tab of page 3 whose steps leave ingredients out: its position (0 is the recipe, 1 and up the variations), its name and how many.</summary>
public sealed record MissingTab(int Tab, string Label, int Count);
