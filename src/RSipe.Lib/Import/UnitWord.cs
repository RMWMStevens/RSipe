using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>
/// What a unit word means: the metric unit and a factor for the amount (1 dl is 100 ml), or a US unit
/// that <see cref="UsUnits"/> converts.
/// </summary>
internal readonly record struct UnitWord(Unit Unit, decimal Factor, UsUnit Us);
