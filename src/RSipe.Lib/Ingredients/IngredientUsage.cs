namespace RSipe.Lib.Ingredients;

/// <summary>
/// What uses an ingredient, for the question before a remove: recipes (of them <see cref="FormerMemberRecipes"/> by a member
/// who left), variations (an author's or a contributed one), food rules of members and groups, and swaps on either side.
/// <see cref="NeedsReplacement"/> is true when the remove needs a replacement: something uses the ingredient, or a
/// frozen tick, an At home row or the record of an earlier removal points at it. <see cref="Named"/> are the recipes the
/// admin can open: the published ones and their own. The rest of <see cref="Recipes"/> are other members' drafts.
/// </summary>
public sealed record IngredientUsage(int Recipes, int FormerMemberRecipes, int Variations, int FoodRules, int Swaps, bool NeedsReplacement, UsedRecipe[] Named);

/// <summary>A recipe that uses an ingredient, with its language for the <c>lang</c> of its name.</summary>
public sealed record UsedRecipe(int Id, string Name, string? Language);
