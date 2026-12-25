namespace RSipe.Lib.Recipes;

/// <summary>One At home item a Cooked save takes packs off.</summary>
/// <param name="ItemId">The item on the caller's At home list.</param>
/// <param name="Had">The packs the sheet showed. The save is refused when the item holds another number by then.</param>
/// <param name="Take">The packs to take off, 1 to <paramref name="Had"/>; all of them takes the item off the list.</param>
public sealed record CookedUse(int ItemId, int Had, int Take);
