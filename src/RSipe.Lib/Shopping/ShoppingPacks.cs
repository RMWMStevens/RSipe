using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>The whole packs that cover a line: 2 packs of 250 g for 300 g.</summary>
public sealed record ShoppingPacks(int Count, PackSize Size);
