using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>A spice limit that a recipe is above, and whose it is.</summary>
/// <param name="Name">The person or the group; <see langword="null"/> for the reader.</param>
/// <param name="IsGroup">True for a group's extra rule.</param>
/// <param name="Max">The limit.</param>
public sealed record SpiceOver(string? Name, bool IsGroup, RecipeSpice Max);

/// <summary>
/// What the spice limits of the people eating say about a recipe as one variation shows it. It is about the whole
/// recipe, so no line is avoided for it. Docs: docs/features/highest-spice-level.md.
/// </summary>
/// <param name="Level">The level the author picked for the recipe; it counts for every variation and for swaps.</param>
/// <param name="Over">The limits the recipe is above; empty when it is within every limit.</param>
/// <param name="Hot">The hot ingredients of the lines shown (<see cref="SpiceSuggestion"/>); empty when nothing is above its limit.</param>
/// <param name="CheckVariation">True when the recipe is within every limit and the variation shown is marked Spicy.</param>
public sealed record SpiceWarning(RecipeSpice Level, IReadOnlyList<SpiceOver> Over, IReadOnlyList<IngredientName> Hot, bool CheckVariation)
{
    /// <summary>
    /// Returns what to say, or <see langword="null"/> for nothing: a recipe without a level, nobody with a limit, or a
    /// recipe within every limit in a variation that is not marked Spicy.
    /// </summary>
    public static SpiceWarning? Of(CheckedFoodRules rules, RecipeSpice level, VariationCode? code, IEnumerable<IngredientName> shown)
    {
        var lowest = rules.Merged.SpiceMax;
        if (level == RecipeSpice.None || lowest == RecipeSpice.None)
            return null;
        if (level <= lowest)
            return code == VariationCode.Spicy ? new SpiceWarning(level, [], [], true) : null;

        var over = new List<SpiceOver>();
        void Add(string? name, bool isGroup, RecipeSpice max)
        {
            if (max != RecipeSpice.None && level > max)
            {
                over.Add(new SpiceOver(name, isGroup, max));
            }
        }

        Add(null, false, rules.Mine.SpiceMax);
        if (rules.Group is { } group)
        {
            foreach (var person in group.People)
            {
                Add(person.Name, false, person.SpiceMax);
            }

            Add(group.GroupName, true, group.Extra.SpiceMax);
        }

        return new SpiceWarning(level, over, SpiceSuggestion.Of(shown), false);
    }
}
