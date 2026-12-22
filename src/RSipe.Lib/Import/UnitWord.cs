using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>
/// What a unit word means: the metric unit and a factor for the amount (1 dl is 100 ml), or a US unit
/// that <see cref="UsUnits"/> converts. A word with <paramref name="InNote"/> is a count of packets and the like: the word
/// goes into the line's note, and with <paramref name="Check"/> the author checks the line, because the weight of a piece may
/// be for something else (no check when a weight or volume is the amount).
/// </summary>
internal readonly record struct UnitWord(Unit Unit, decimal Factor, UsUnit Us, bool InNote = false, bool Check = false);
