using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.DAL.Entities;

/// <summary>
/// One extra food rule of a group, for the people it cooks for who don't use the app: an ingredient or one allergen to
/// avoid (the group's diet is <see cref="Group.Diet"/>). Like <see cref="FoodRule"/>, but with no dislikes. The database
/// deletes a group's rules with it. Every member's checks count them, without saying which member holds them. A warning from one names the group.
/// </summary>
public sealed class GroupFoodRule
{
    public int Id { get; set; }

    public int GroupId { get; set; }

    /// <summary><see cref="FoodRuleKind.AvoidIngredient"/> or <see cref="FoodRuleKind.AvoidAllergen"/>.</summary>
    public FoodRuleKind Kind { get; set; }

    /// <summary>The catalogue ingredient, for <see cref="FoodRuleKind.AvoidIngredient"/>.</summary>
    public int? IngredientId { get; set; }

    /// <summary>One allergen flag, for <see cref="FoodRuleKind.AvoidAllergen"/>.</summary>
    public Allergens? Allergen { get; set; }
}
