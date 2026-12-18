using RSipe.Lib.Ingredients;
using Flags = RSipe.Lib.Ingredients.Allergens;

namespace RSipe.Client.Services;

/// <summary>
/// The fields of the add and edit form of an ingredient, as the admin fills them. The allergens are the boxes ticked
/// (<see cref="Ticked"/>) or "None of these" (<see cref="NoneOfThese"/>); with neither, the allergens are not known.
/// </summary>
public sealed class IngredientDraft
{
    public string NameNl { get; set; } = "";

    public string PluralNl { get; set; } = "";

    public string NameEn { get; set; } = "";

    public string PluralEn { get; set; } = "";

    public DietLevel? Diet { get; set; }

    public Flags Ticked { get; set; }

    public bool NoneOfThese { get; set; }

    /// <summary>Returns the allergens the form says, or <see langword="null"/> when neither a box nor "None of these" is ticked.</summary>
    public Flags? Allergens => Ticked != Flags.None ? Ticked : NoneOfThese ? Flags.None : null;

    public static IngredientDraft Of(AdminIngredient ingredient) => new()
    {
        NameNl = ingredient.NameNl ?? "",
        PluralNl = ingredient.PluralNl ?? "",
        NameEn = ingredient.NameEn ?? "",
        PluralEn = ingredient.PluralEn ?? "",
        Diet = ingredient.Diet,
        Ticked = ingredient.Allergens ?? Flags.None,
        NoneOfThese = ingredient.Allergens == Flags.None,
    };

    public IngredientAdminSave ToSave() => new(NameNl, PluralNl, NameEn, PluralEn, Diet, Allergens);
}
