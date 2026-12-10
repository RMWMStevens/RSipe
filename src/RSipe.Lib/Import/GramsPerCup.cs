namespace RSipe.Lib.Import;

/// <summary>The grams in one cup of a catalogue ingredient, for turning a cup into grams.</summary>
public sealed record GramsPerCup(int IngredientId, int Grams);
