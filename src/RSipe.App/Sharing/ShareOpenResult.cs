using RSipe.Lib.Recipes;

namespace RSipe.App.Sharing;

/// <summary>What opening a code returns: the recipe for <see cref="ShareOpenOutcome.Found"/>, the time to wait for <see cref="ShareOpenOutcome.TooMany"/>.</summary>
public sealed record ShareOpenResult(ShareOpenOutcome Outcome, RecipeDetails? Recipe, TimeSpan Wait)
{
    public static ShareOpenResult Gone { get; } = new(ShareOpenOutcome.Gone, null, TimeSpan.Zero);

    public static ShareOpenResult Found(RecipeDetails recipe) => new(ShareOpenOutcome.Found, recipe, TimeSpan.Zero);

    public static ShareOpenResult TooMany(TimeSpan wait) => new(ShareOpenOutcome.TooMany, null, wait);
}
