using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.DAL.Entities;

/// <summary>
/// One of a member's food rules: an ingredient to avoid or not to like, or one allergen to avoid. The
/// member's diet is <see cref="User.Diet"/>. Only the member changes their rules. While the member shares them
/// (<see cref="User.ShareFoodRules"/>), they also count, with the member's name, in the checks of the people in a group
/// both accepted (<c>GroupRuleSource</c>).
/// </summary>
public sealed class FoodRule
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public FoodRuleKind Kind { get; set; }

    /// <summary>The catalogue ingredient, for <see cref="FoodRuleKind.AvoidIngredient"/> and <see cref="FoodRuleKind.DislikeIngredient"/>.</summary>
    public int? IngredientId { get; set; }

    /// <summary>One allergen flag, for <see cref="FoodRuleKind.AvoidAllergen"/>.</summary>
    public Allergens? Allergen { get; set; }
}
