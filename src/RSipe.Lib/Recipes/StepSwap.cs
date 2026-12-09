namespace RSipe.Lib.Recipes;

/// <summary>
/// A word that a variation swapped into a step's text: <see cref="Start"/> and <see cref="Length"/> are
/// the characters of the step's (changed) text, and <see cref="InsteadOf"/> is the name it replaces.
/// </summary>
public readonly record struct StepSwap(int Start, int Length, string InsteadOf);
