namespace RSipe.DAL.Entities;

/// <summary>
/// A step of a variation. It replaces the base step at <see cref="ReplacesStep"/>, or follows the base step
/// at <see cref="AfterStep"/> (-1 for before the first). Both are positions in the recipe's steps.
/// </summary>
public sealed class VariationStep
{
    public int Id { get; set; }

    public int VariationId { get; set; }

    public int Position { get; set; }

    public string Text { get; set; } = "";

    public int? DurationMinutes { get; set; }

    public bool IsPrep { get; set; }

    public int? ReplacesStep { get; set; }

    public int? AfterStep { get; set; }
}
