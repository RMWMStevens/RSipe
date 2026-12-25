using System.Text.Json.Serialization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// The food rules of guests without an account: a diet, allergens and ingredients to leave out, with no name. They come
/// from the recipe list's filters (Diet, Without allergens, Leave out), are checked next to the rules of who is eating,
/// and can be kept with a week plan meal, where everyone who sees the plan reads them. A rule can be health data: never
/// log it. See docs/features/guest-rules.md.
/// </summary>
/// <param name="Diet">Vegan, Vegetarian or Fish (the filter's "Pescatarian"); <see langword="null"/> for none.</param>
/// <param name="Allergens">The allergens to leave out, as flags.</param>
/// <param name="Without">Catalogue ingredients to leave out.</param>
public sealed record GuestRules(DietLevel? Diet, Allergens Allergens, IReadOnlyList<IngredientName> Without)
{
    /// <summary>No rules at all.</summary>
    public static GuestRules None { get; } = new(null, Allergens.None, []);

    [JsonIgnore]
    public bool IsEmpty => Diet is null && Allergens == Allergens.None && Without.Count == 0;

    /// <summary>True when the values are ones the filters can give: what a save may hold.</summary>
    [JsonIgnore]
    public bool IsValid =>
        Diet is null or DietLevel.Vegan or DietLevel.Vegetarian or DietLevel.Fish
        && (Allergens & ~FoodRulesRules.AllAllergens) == 0
        // A body without the list gives null here: the JSON reader does not enforce the non-nullable parameters.
        && Without is not null && Without.Count <= FoodRulesRules.IngredientsMax && Without.All(ingredient => ingredient is not null);

    /// <summary>Returns the rules of both: the strictest diet, every allergen and every ingredient.</summary>
    public GuestRules With(GuestRules other) => new(
        FoodRuleMerge.Strictest(Diet, other.Diet),
        Allergens | other.Allergens,
        [.. Without.Concat(other.Without).DistinctBy(ingredient => ingredient.Id)]);

    /// <summary>Returns these rules but the ones in <paramref name="stopped"/>: a diet in it stops the diet, whichever it is.</summary>
    public GuestRules Except(GuestRules stopped) => new(
        stopped.Diet is null ? Diet : null,
        Allergens & ~stopped.Allergens,
        [.. Without.Where(ingredient => stopped.Without.All(other => other.Id != ingredient.Id))]);

    /// <summary>Returns <paramref name="rules"/> made as strict as these too.</summary>
    public FoodRules Stricter(FoodRules rules) => new(
        FoodRuleMerge.Strictest(rules.Diet, Diet),
        rules.AvoidAllergens | Allergens,
        [.. rules.AvoidIngredients.Concat(Without).DistinctBy(ingredient => ingredient.Id)],
        rules.DislikeIngredients,
        SpiceMax: rules.SpiceMax);

    /// <summary>The rules as the check of one ingredient reads them.</summary>
    public FoodRules AsFoodRules() => new(Diet, Allergens, Without, []);
}
