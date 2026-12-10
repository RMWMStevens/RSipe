using RSipe.Lib.Recipes;

namespace RSipe.DAL.Entities;

/// <summary>
/// A named set of changes to a recipe, in the author's order. A save re-creates it with the recipe's
/// lines and steps.
/// </summary>
public sealed class Variation
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int Position { get; set; }

    public string Name { get; set; } = "";

    /// <summary>What the variation is for; a number in the database, so a code keeps its number.</summary>
    public VariationCode Code { get; set; }

    public List<VariationChange> Changes { get; set; } = [];

    public List<VariationStep> Steps { get; set; } = [];
}
