using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>An ingredient line of a recipe, in the author's order.</summary>
public sealed class RecipeIngredient
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int Position { get; set; }

    public decimal? Amount { get; set; }

    public Unit Unit { get; set; }

    public int IngredientId { get; set; }

    public Ingredient Ingredient { get; set; } = null!;

    /// <summary>The heading the line sits under, such as "For the sauce"; empty for the first group.</summary>
    public string? Section { get; set; }

    public string? Note { get; set; }

    public bool DontScale { get; set; }
}
