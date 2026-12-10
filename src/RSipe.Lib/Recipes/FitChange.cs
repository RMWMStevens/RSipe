namespace RSipe.Lib.Recipes;

/// <summary>A change of a contributed variation: the base line it points at by position, and the copy it was made for.</summary>
public readonly record struct FitChange(int? FromLine, BaseLineCopy? Was);
