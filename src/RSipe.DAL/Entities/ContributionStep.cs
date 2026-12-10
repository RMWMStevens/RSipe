namespace RSipe.DAL.Entities;

/// <summary>
/// A step of a <see cref="Contribution"/>, as <see cref="VariationStep"/> is for an author's variation. It replaces
/// the base step at <see cref="ReplacesStep"/>, or follows the base step at <see cref="AfterStep"/> (-1 for before the
/// first). <see cref="WasText"/> copies the text of that base step when the step was made; it is empty for -1.
/// </summary>
public sealed class ContributionStep
{
    public int Id { get; set; }

    public int ContributionId { get; set; }

    public int Position { get; set; }

    public string Text { get; set; } = "";

    public int? DurationMinutes { get; set; }

    public bool IsPrep { get; set; }

    public int? ReplacesStep { get; set; }

    public int? AfterStep { get; set; }

    public string? WasText { get; set; }
}
