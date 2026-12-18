using System.Globalization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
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

    /// <summary>The NEVO food linked, or <see langword="null"/> for none.</summary>
    public NevoFoodInfo? Nevo { get; set; }

    /// <summary>The grams of one piece as typed; empty for none.</summary>
    public string GramsPerPiece { get; set; } = "";

    public static IngredientDraft Of(AdminIngredient ingredient) => new()
    {
        Nevo = ingredient.Nevo,
        GramsPerPiece = ingredient.GramsPerPiece is { } grams ? grams.ToString("0.##", CultureInfo.InvariantCulture) : "",
        NameNl = ingredient.NameNl ?? "",
        PluralNl = ingredient.PluralNl ?? "",
        NameEn = ingredient.NameEn ?? "",
        PluralEn = ingredient.PluralEn ?? "",
        Diet = ingredient.Diet,
        Ticked = ingredient.Allergens ?? Flags.None,
        NoneOfThese = ingredient.Allergens == Flags.None,
    };

    /// <summary>
    /// Returns what the form says. Grams per piece that are not a number go as 0, which the server refuses with the rule for
    /// that field, so the form shows its error under it.
    /// </summary>
    public IngredientAdminSave ToSave() => new(NameNl, PluralNl, NameEn, PluralEn, Diet, Allergens, Nevo?.Code, Grams());

    private decimal? Grams() =>
        string.IsNullOrWhiteSpace(GramsPerPiece) ? null : AmountText.TryParse(GramsPerPiece, out var grams) ? grams : 0m;
}
