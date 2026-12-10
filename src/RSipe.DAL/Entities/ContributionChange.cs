using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// One change of a <see cref="Contribution"/>, as <see cref="VariationChange"/> is for an author's variation. The
/// <c>Was*</c> columns copy the base line at <see cref="FromLine"/> (ingredient, amount, unit) when the change was made.
/// </summary>
public sealed class ContributionChange
{
    public int Id { get; set; }

    public int ContributionId { get; set; }

    public int Position { get; set; }

    public VariationChangeKind Kind { get; set; }

    /// <summary>The position of the base line a replace or a leave-out points at.</summary>
    public int? FromLine { get; set; }

    public int? WasIngredientId { get; set; }

    public Ingredient? WasIngredient { get; set; }

    public decimal? WasAmount { get; set; }

    public Unit WasUnit { get; set; }

    public decimal? Amount { get; set; }

    public Unit Unit { get; set; }

    /// <summary>The ingredient the change brings in; empty for a leave-out.</summary>
    public int? IngredientId { get; set; }

    public Ingredient? Ingredient { get; set; }

    public string? Section { get; set; }

    public string? Note { get; set; }

    public bool DontScale { get; set; }
}
