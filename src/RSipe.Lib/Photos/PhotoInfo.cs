namespace RSipe.Lib.Photos;

/// <summary>
/// A stored photo as the recipe's answer names it: the random name in its address, and the sizes of
/// both versions, so a page can reserve the space before the image arrives.
/// </summary>
public sealed record PhotoInfo(string Name, int Width, int Height, int SmallWidth, int SmallHeight);
