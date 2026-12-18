using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// An ingredient of the shared catalogue that recipe lines point to. It has a name in at least one
/// language. Each label is empty while unknown.
/// </summary>
public sealed class Ingredient
{
    public int Id { get; set; }

    public string? NameNl { get; set; }

    public string? PluralNl { get; set; }

    public string? NameEn { get; set; }

    public string? PluralEn { get; set; }

    /// <summary><see cref="NameNl"/> as <c>TextNormalizer</c> writes it; unique.</summary>
    public string? NameNlNormalized { get; set; }

    /// <summary><see cref="NameEn"/> as <c>TextNormalizer</c> writes it; unique.</summary>
    public string? NameEnNormalized { get; set; }

    public DietLevel? Diet { get; set; }

    public Allergens? Allergens { get; set; }

    public int? DaysFresh { get; set; }

    public SupermarketSection? Section { get; set; }

    public bool? IsStaple { get; set; }

    /// <summary>
    /// The grams in one US cup of this ingredient, for an import that turns a cup into grams. Empty
    /// for an ingredient with no value; a liquid has none, as a cup of it becomes ml.
    /// </summary>
    public int? GramsPerCup { get; set; }

    /// <summary>The code of the NEVO food whose values stand for this ingredient (<see cref="Nevo"/>). Empty for an ingredient with none.</summary>
    public int? NevoCode { get; set; }

    /// <summary>The NEVO food of <see cref="NevoCode"/>; always loaded with the ingredient.</summary>
    public NevoFood? Nevo { get; set; }

    /// <summary>The grams of one piece, for a recipe line counted in pieces or with no unit. Empty for an ingredient with no value.</summary>
    public decimal? GramsPerPiece { get; set; }

    /// <summary>
    /// The content of the pack this ingredient is sold in, in <see cref="PackUnit"/>, for the shopping list.
    /// Empty for an ingredient that is not sold in fixed packs; set together with <see cref="PackUnit"/>.
    /// </summary>
    public int? PackAmount { get; set; }

    /// <summary>The unit of <see cref="PackAmount"/>: <see cref="Unit.Gram"/>, <see cref="Unit.Millilitre"/> or <see cref="Unit.Piece"/>.</summary>
    public Unit? PackUnit { get; set; }

    /// <summary>
    /// The shorter words cooks write for this ingredient, in both languages, separated by
    /// <see cref="IngredientName.ShortNamesSeparator"/>: "boter" for roomboter. A step that says one of them counts
    /// as naming the ingredient. Empty for an ingredient with none.
    /// </summary>
    public string? ShortNames { get; set; }

    /// <summary>
    /// The language (<c>nl</c> or <c>en</c>) of the name that the translation service made, or null when a person gave every name
    /// (a member-added ingredient has one name). A name a person gave is never replaced: the sweep fills only an empty language.
    /// </summary>
    public string? MachineNameLanguage { get; set; }

    /// <summary>True when a person checked the labels; the seed list counts as checked.</summary>
    public bool LabelsVerified { get; set; }

    /// <summary>
    /// The time of the admin's last save of this row on the admin page, or of its creation there. Empty for a row nobody
    /// touched. A later seed migration skips a row that has a time here, so the admin's work stays.
    /// </summary>
    public DateTime? EditedByAdminAt { get; set; }
}
