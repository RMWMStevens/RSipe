using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Components;

/// <summary>
/// The "Make it vegan", "Make it vegetarian", "Make it dairy free" and "Make it gluten free" options of the recipe page: which
/// of them the recipe offers now, which pill leads to which, and where each option goes. The author makes it in the editor, up
/// to the limit of variations; anyone else adds a variation to a published recipe. Nothing is saved until the member saves.
/// A code hides once a variation with that code exists, the author's or a contributed one the reader can see; for the
/// recipe's author, only one that needs no update (<see cref="MakeVariation.OfferedToReaders"/>). Docs: docs/features/swaps.md.
/// </summary>
public sealed class MakeItOffer
{
    private readonly RecipeDetails _recipe;
    private readonly bool _fromFind;

    /// <param name="recipe">The recipe as the API sent it: the labels of its ingredients and its variations decide.</param>
    /// <param name="fromFind">True when the recipe page was opened from the Find page: the links carry it, so Back there still goes to Find.</param>
    public MakeItOffer(RecipeDetails recipe, bool fromFind)
    {
        _recipe = recipe;
        _fromFind = fromFind;
        Codes = CanMake(recipe) ? [.. MakeVariation.Codes.Where(code => MakeVariation.OfferedToReaders(recipe, code))] : [];
    }

    /// <summary>The codes the recipe offers, in the order of <see cref="MakeVariation.Codes"/>.</summary>
    public IReadOnlyList<VariationCode> Codes { get; }

    /// <summary>Returns the offered codes the diet pill leads to: none when the diet is not a pill that offers one.</summary>
    public IReadOnlyList<VariationCode> ForDiet(DietLevel diet) => [.. MakeVariation.ForDiet(diet).Where(Codes.Contains)];

    /// <summary>Returns the offered codes the pill of an allergen leads to.</summary>
    public IReadOnlyList<VariationCode> ForAllergen(Allergens allergen) => [.. MakeVariation.ForAllergen(allergen).Where(Codes.Contains)];

    /// <summary>Returns the address of the option: the editor for the author, the page that adds a contributed variation for anyone else.</summary>
    public string Address(VariationCode code)
    {
        var make = $"make={code.ToString().ToLowerInvariant()}";
        var query = RecipeText.WithFromFind("?" + make, _fromFind);
        return _recipe.IsMine ? $"recipes/{_recipe.Id}/edit/ingredients{query}" : $"recipes/{_recipe.Id}/variations/new{query}";
    }

    private static bool CanMake(RecipeDetails recipe) => recipe.IsMine ? recipe.Variations.Count < RecipeRules.VariationsMax : !recipe.IsDraft;
}
