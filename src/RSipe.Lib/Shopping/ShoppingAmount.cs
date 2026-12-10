using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// An amount in the unit a total uses: <see cref="Unit.Piece"/> (also for no unit), <see cref="Unit.Gram"/>,
/// <see cref="Unit.Millilitre"/>, <see cref="Unit.Tablespoon"/>, <see cref="Unit.Teaspoon"/> or <see cref="Unit.Pinch"/>.
/// </summary>
public sealed record ShoppingAmount(decimal Value, Unit Unit);
