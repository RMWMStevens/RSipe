using RSipe.Lib.Recipes;

namespace RSipe.App.Sharing;

/// <summary>
/// What opening a code returns: for <see cref="ShareOpenOutcome.Found"/> the recipe, or the photo when a photo
/// was asked for; for <see cref="ShareOpenOutcome.TooMany"/> the time to wait.
/// </summary>
public sealed record ShareOpenResult(ShareOpenOutcome Outcome, RecipeDetails? Recipe, TimeSpan Wait, FileStream? Photo = null)
{
    public static ShareOpenResult Gone { get; } = new(ShareOpenOutcome.Gone, null, TimeSpan.Zero);

    public static ShareOpenResult Found(RecipeDetails recipe) => new(ShareOpenOutcome.Found, recipe, TimeSpan.Zero);

    public static ShareOpenResult FoundPhoto(FileStream photo) => new(ShareOpenOutcome.Found, null, TimeSpan.Zero, photo);

    public static ShareOpenResult TooMany(TimeSpan wait) => new(ShareOpenOutcome.TooMany, null, wait);
}
