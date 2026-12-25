namespace RSipe.Lib.Recipes;

/// <summary>
/// One At home item a Cooked save takes packs off, as the sheet showed it: the save is refused when the item holds
/// another ingredient, pack or number by then.
/// </summary>
/// <param name="ItemId">The item on the caller's At home list.</param>
/// <param name="IngredientId">The item's ingredient.</param>
/// <param name="Pack">The item's pack, or <see langword="null"/> without an amount.</param>
/// <param name="Had">The packs the item held.</param>
/// <param name="Take">The packs to take off, 1 to <paramref name="Had"/>; all of them takes the item off the list.</param>
public sealed record CookedUse(int ItemId, int IngredientId, PackSize? Pack, int Had, int Take);
