using RSipe.Lib.Swaps;

namespace RSipe.App.Swaps;

/// <summary>The answer of an add or a change of a swap: the swap, the rule it broke, or "not there".</summary>
public sealed record SwapResult(CatalogueSwap? Swap, SwapProblem? Problem, bool NotFound)
{
    public static SwapResult Missing { get; } = new(null, null, true);

    public static SwapResult Done(CatalogueSwap swap) => new(swap, null, false);

    public static SwapResult Rejected(SwapProblem problem) => new(null, problem, false);
}
