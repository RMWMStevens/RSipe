namespace RSipe.DAL.Entities;

/// <summary>A step of a recipe, in the author's order.</summary>
public sealed class Step
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int Position { get; set; }

    public string Text { get; set; } = "";

    public int? DurationMinutes { get; set; }

    /// <summary>True for a prep step, which the prep-first layout lists before the cooking steps.</summary>
    public bool IsPrep { get; set; }
}
