using RSipe.Lib.Food;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>
/// A catalogue swap that a recipe shows: <see cref="To"/> stands where <see cref="From"/> is written. <see cref="Why"/> is what
/// the rules say about <see cref="From"/> (an avoid), and <see cref="Tip"/> is the swap's tip in the app's language.
/// </summary>
public sealed record MadeSwap(IngredientName From, IngredientName To, LineCheck Why, string? Tip);
