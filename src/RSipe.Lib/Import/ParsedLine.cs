using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>An ingredient line after reading, as the editor takes it.</summary>
/// <param name="Amount">The amount, or <see langword="null"/> when the line has none.</param>
/// <param name="Unit">The unit, always one of the metric units.</param>
/// <param name="Ingredient">The catalogue ingredient with exactly this name, or <see langword="null"/>.</param>
/// <param name="NewName">The name for a new ingredient when <paramref name="Ingredient"/> is <see langword="null"/>.</param>
/// <param name="Note">Text after a comma or in brackets.</param>
/// <param name="ToCheck">True when the author must look at the line: it could not be read whole, it holds a gap, it was read with a US unit that has a UK size, or the AI picked its ingredient.</param>
/// <param name="UsConverted">True when a US unit was turned into a metric one.</param>
/// <param name="Uk">For a line read with a US pint, quart, gallon or fluid ounce: the UK value of the same amount, else <see langword="null"/>. Such a line is also marked to check.</param>
public sealed record ParsedLine(
    decimal? Amount, Unit Unit, IngredientName? Ingredient, string NewName, string Note, bool ToCheck, bool UsConverted, UkValue? Uk = null);
