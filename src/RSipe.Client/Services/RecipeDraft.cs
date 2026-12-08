using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>The whole recipe as the editor holds it, with numbers as typed.</summary>
public sealed class RecipeDraft
{
    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public RecipeTypes Types { get; set; }

    public string YieldText { get; set; } = "4";

    public YieldUnit YieldUnit { get; set; }

    /// <summary>Empty while "Ready in" follows the sum of the step durations.</summary>
    public string ReadyInText { get; set; } = "";

    public StepLayout Layout { get; set; }

    public SourceKind Source { get; set; }

    public string SourceName { get; set; } = "";

    public string SourceBrand { get; set; } = "";

    public string SourceLink { get; set; } = "";

    public List<LineDraft> Lines { get; } = [];

    public List<StepDraft> Steps { get; } = [];

    /// <summary>The sum of the step durations, or <see langword="null"/> when no step has one.</summary>
    public int? StepMinutes => Steps.Any(step => step.Minutes is not null) ? Steps.Sum(step => step.Minutes ?? 0) : null;

    /// <summary>Puts the prep steps before the cook steps, each in their own order, as the prep-first layout lists them.</summary>
    public void OrderPrepFirst()
    {
        var ordered = Steps.Where(step => step.IsPrep).Concat(Steps.Where(step => !step.IsPrep)).ToList();
        Steps.Clear();
        Steps.AddRange(ordered);
    }
}
