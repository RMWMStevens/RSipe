namespace RSipe.Lib.Cooking;

/// <summary>Which screen of cooking mode is open.</summary>
public enum CookingScreenKind
{
    /// <summary>The ingredients to tick off. The first screen.</summary>
    Ingredients,

    /// <summary>One step.</summary>
    Step,

    /// <summary>"All steps": the ingredients' count and every step.</summary>
    Overview,
}

/// <summary>
/// One screen of cooking mode. <see cref="Step"/> is the step's number on the recipe page (prep and
/// cook steps run on). On the overview it is the step the cook was on, or 0 when none; on the ingredients
/// it is 0.
/// </summary>
public readonly record struct CookingScreen(CookingScreenKind Kind, int Step = 0)
{
    public static CookingScreen Ingredients => new(CookingScreenKind.Ingredients);

    public static CookingScreen ForStep(int step) => new(CookingScreenKind.Step, step);

    /// <summary>The overview, which marks <paramref name="step"/> (0 for none) as the one the cook is on.</summary>
    public static CookingScreen Overview(int step = 0) => new(CookingScreenKind.Overview, step);

    /// <summary>
    /// The screen after this one in a recipe with <paramref name="stepCount"/> steps: the ingredients
    /// lead to step 1, each step to the next, and the last step to the overview.
    /// </summary>
    public CookingScreen Next(int stepCount) => Kind switch
    {
        CookingScreenKind.Ingredients => ForStep(1),
        CookingScreenKind.Step when Step < stepCount => ForStep(Step + 1),
        _ => Overview(stepCount),
    };

    /// <summary>The screen before this one: step 1 goes back to the ingredients.</summary>
    public CookingScreen Previous(int stepCount) => Kind switch
    {
        CookingScreenKind.Step when Step > 1 => ForStep(Step - 1),
        CookingScreenKind.Overview => ForStep(Step > 0 ? Step : stepCount),
        _ => Ingredients,
    };

    /// <summary>
    /// This screen when the recipe has it, else the ingredients: for a kept place whose step is not
    /// in a recipe with <paramref name="stepCount"/> steps.
    /// </summary>
    public CookingScreen Valid(int stepCount) => Kind switch
    {
        CookingScreenKind.Step when Step < 1 || Step > stepCount => Ingredients,
        CookingScreenKind.Overview when Step > stepCount => Overview(),
        _ => this,
    };
}
