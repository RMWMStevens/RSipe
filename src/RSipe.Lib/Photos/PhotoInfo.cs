namespace RSipe.Lib.Photos;

/// <summary>
/// A stored photo as the recipe's answer names it: the random name in its address, and the sizes of
/// both versions, so a page can reserve the space before the image arrives. <paramref name="FromOpenFoodFacts"/> is true for a box
/// photo the server took from Open Food Facts: the pages that show it credit its contributors.
/// </summary>
public sealed record PhotoInfo(string Name, int Width, int Height, int SmallWidth, int SmallHeight, bool FromOpenFoodFacts = false);
