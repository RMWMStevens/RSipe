namespace RSipe.Lib.Import;

/// <summary>
/// What a US pint, quart, gallon or fluid ounce line would be in UK measures: shown to the author
/// under the "check this line" mark, never saved.
/// </summary>
/// <param name="Unit">The US unit the line was read with.</param>
/// <param name="Millilitres">The same amount in UK units, in ml, rounded as <see cref="RSipe.Lib.Recipes.Scaling"/> rounds ml.</param>
public sealed record UkValue(UsUnit Unit, decimal Millilitres);
