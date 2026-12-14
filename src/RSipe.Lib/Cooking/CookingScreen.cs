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

    /// <summary>
    /// The screen a swipe goes to: the same as the Next and Back buttons of a step. The ingredients have
    /// no screen before them, and the overview is not in the row of steps, so a swipe there stays.
    /// </summary>
    public CookingScreen Swipe(CookingMove move, int stepCount) => (Kind, move) switch
    {
        (CookingScreenKind.Overview, _) => this,
        (_, CookingMove.Next) => Next(stepCount),
        (CookingScreenKind.Step, CookingMove.Previous) => Previous(),
        _ => this,
    };

    /// <summary>Where the X (and Back) on the overview goes: the step the cook was on, or the ingredients when there was none.</summary>
    public CookingScreen LeaveOverview() => Step >= 1 ? ForStep(Step) : Ingredients;

    /// <summary>The screen before a step: step 1 goes back to the ingredients.</summary>
    public CookingScreen Previous() => Kind == CookingScreenKind.Step && Step > 1 ? ForStep(Step - 1) : Ingredients;

    /// <summary>
    /// Whether this screen comes after <paramref name="other"/> in the row: the ingredients, then the steps in
    /// order, then the overview. Cooking mode slides a new screen in from the side it is on.
    /// </summary>
    public bool IsAfter(CookingScreen other) => Position > other.Position;

    private int Position => Kind switch
    {
        CookingScreenKind.Ingredients => 0,
        CookingScreenKind.Step => Step,
        _ => int.MaxValue,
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
