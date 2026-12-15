using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// A swap of the catalogue: <see cref="ToIngredientId"/> can stand where <see cref="FromIngredientId"/> is written. A line's
/// new amount is its amount times <see cref="Factor"/>, in <see cref="Unit"/> when it has one. The swaps of one ingredient
/// are in preference order by <see cref="Position"/>, and the first that fits a member's rules wins. The seed fills the table
/// once, and after that the admin keeps it. An ingredient with a swap can't be deleted.
/// </summary>
public sealed class IngredientSwap
{
    public int Id { get; set; }

    public int FromIngredientId { get; set; }

    public int ToIngredientId { get; set; }

    public decimal Factor { get; set; }

    /// <summary>The unit of the new amount, or <see langword="null"/> to keep the line's own unit.</summary>
    public Unit? Unit { get; set; }

    public string? TipNl { get; set; }

    public string? TipEn { get; set; }

    /// <summary>The place among the swaps of the same <see cref="FromIngredientId"/>, from 0.</summary>
    public int Position { get; set; }
}
