using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>The limits of a save of food rules, and its checks that need no database.</summary>
public static class FoodRulesRules
{
    /// <summary>The most ingredient rules, avoid and dislike together.</summary>
    public const int IngredientsMax = 50;

    /// <summary>The 14 allergens, one flag each, in the catalogue's order.</summary>
    public static readonly IReadOnlyList<Allergens> SingleAllergens = [.. Enum.GetValues<Allergens>().Where(allergen => allergen != Allergens.None)];

    /// <summary>Every allergen flag.</summary>
    public static readonly Allergens AllAllergens = SingleAllergens.Aggregate(Allergens.None, (all, one) => all | one);

    /// <summary>Returns the first rule the save breaks, or <see langword="null"/> when it keeps to them all.</summary>
    public static FoodRuleProblem? Check(FoodRulesSave save)
    {
        // A body without a list gives null here: the JSON reader does not enforce the non-nullable parameters.
        if (save.AvoidIngredients is null || save.DislikeIngredients is null)
            return FoodRuleProblem.MissingList;
        if (save.Diet is not (null or DietLevel.Vegetarian or DietLevel.Vegan))
            return FoodRuleProblem.UnknownDiet;
        if ((save.AvoidAllergens & ~AllAllergens) != 0)
            return FoodRuleProblem.UnknownAllergen;
        // "At most Hot" is no limit, so Hot is not a value.
        if (save.SpiceMax is not (null or RecipeSpice.None or RecipeSpice.NotSpicy or RecipeSpice.Mild or RecipeSpice.Medium))
            return FoodRuleProblem.UnknownSpice;
        if (save.AvoidIngredients.Count + save.DislikeIngredients.Count > IngredientsMax)
            return FoodRuleProblem.TooMany;
        if (save.AvoidIngredients.Distinct().Count() < save.AvoidIngredients.Count || save.DislikeIngredients.Distinct().Count() < save.DislikeIngredients.Count)
            return FoodRuleProblem.RepeatedIngredient;
        return save.AvoidIngredients.Intersect(save.DislikeIngredients).Any() ? FoodRuleProblem.InBothLists : null;
    }
}
