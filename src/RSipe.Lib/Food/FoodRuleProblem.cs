namespace RSipe.Lib.Food;

/// <summary>A rule a save of food rules breaks. Only its name is ever logged, never a value of the save.</summary>
public enum FoodRuleProblem
{
    UnknownDiet,
    UnknownAllergen,
    TooMany,
    RepeatedIngredient,
    InBothLists,

    /// <summary>An ingredient id that is not in the catalogue, or that the member may not see.</summary>
    UnknownIngredient,
}
