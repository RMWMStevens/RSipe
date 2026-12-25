namespace RSipe.Lib.Recipes;

/// <summary>
/// The parts of a recipe outside its lines, steps and variations that differ between two states of it (<see cref="RecipeDiff"/>).
/// The two order flags are set only when the same ingredients or steps stand in another order.
/// </summary>
[Flags]
public enum RecipeDiffFields
{
    None = 0,
    Name = 1,
    Description = 2,
    Types = 4,
    Seasons = 8,
    Yield = 16,
    ReadyIn = 32,
    Layout = 64,
    Language = 128,
    Source = 256,
    IngredientOrder = 512,
    StepOrder = 1024,
    Style = 2048,
    Spice = 4096,
}
