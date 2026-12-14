namespace RSipe.Lib.Food;

/// <summary>The path of the food rules API, for the server and the client.</summary>
public static class FoodRulePaths
{
    public const string FoodRules = "/api/v1/me/food-rules";

    /// <summary>The caller's own rules with the part of their default group, for the checks.</summary>
    public const string CheckedFoodRules = "/api/v1/me/checked-food-rules";
}
