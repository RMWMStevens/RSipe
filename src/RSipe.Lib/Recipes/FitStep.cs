namespace RSipe.Lib.Recipes;

/// <summary>
/// A step of a contributed variation: the base step it replaces or follows by position (<c>AfterStep</c> is -1 for
/// before the first), and the text of that base step as it was when the variation was made.
/// </summary>
public readonly record struct FitStep(int? ReplacesStep, int? AfterStep, string? WasText);
