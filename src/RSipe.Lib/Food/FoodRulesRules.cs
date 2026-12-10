using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>The limits of a save of food rules, and its checks that need no database.</summary>
public static class FoodRulesRules
{
    /// <summary>The most ingredient rules, avoid and dislike together.</summary>
    public const int IngredientsMax = 50;

    /// <summary>Every allergen flag.</summary>
    public static readonly Allergens AllAllergens = Enum.GetValues<Allergens>().Aggregate(Allergens.None, (all, one) => all | one);

    /// <summary>Returns the first rule the save breaks, or <see langword="null"/> when it keeps to them all.</summary>
    public static FoodRuleProblem? Check(FoodRulesSave save)
    {
        if (save.Diet is not (null or DietLevel.Vegetarian or DietLevel.Vegan))
            return FoodRuleProblem.UnknownDiet;
        if ((save.AvoidAllergens & ~AllAllergens) != 0)
            return FoodRuleProblem.UnknownAllergen;
        if (save.AvoidIngredients.Count + save.DislikeIngredients.Count > IngredientsMax)
            return FoodRuleProblem.TooMany;
        if (save.AvoidIngredients.Distinct().Count() < save.AvoidIngredients.Count || save.DislikeIngredients.Distinct().Count() < save.DislikeIngredients.Count)
            return FoodRuleProblem.RepeatedIngredient;
        return save.AvoidIngredients.Intersect(save.DislikeIngredients).Any() ? FoodRuleProblem.InBothLists : null;
    }
}
