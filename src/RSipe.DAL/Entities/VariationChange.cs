using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// One change of a variation: a base ingredient line replaced or left out, or a line added. The base line
/// is a position in the recipe's ingredient list, not an id: a save re-creates the lines.
/// </summary>
public sealed class VariationChange
{
    public int Id { get; set; }

    public int VariationId { get; set; }

    public int Position { get; set; }

    public VariationChangeKind Kind { get; set; }

    /// <summary>The position of the base line a replace or a leave-out points at.</summary>
    public int? FromLine { get; set; }

    public decimal? Amount { get; set; }

    public Unit Unit { get; set; }

    /// <summary>The ingredient the change brings in; empty for a leave-out.</summary>
    public int? IngredientId { get; set; }

    public Ingredient? Ingredient { get; set; }

    public string? Section { get; set; }

    public string? Note { get; set; }

    public bool DontScale { get; set; }
}
