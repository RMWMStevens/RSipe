namespace RSipe.Lib.Recipes;

/// <summary>
/// The pack an ingredient is sold in, from the catalogue: 250 g, 200 ml or 6 pieces. <see cref="Unit"/> is
/// <see cref="Unit.Gram"/>, <see cref="Unit.Millilitre"/> or <see cref="Unit.Piece"/>.
/// </summary>
public sealed record PackSize(int Amount, Unit Unit);
