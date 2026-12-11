using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// An avoided ingredient named in a step's text: <see cref="Start"/> and <see cref="Length"/> are the
/// characters of the step's text, and <see cref="Ingredient"/> is the ingredient named there.
/// </summary>
public readonly record struct StepStrike(int Start, int Length, IngredientName Ingredient);
