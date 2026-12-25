using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// "Add to my recipes" and "Remove from my recipes" of the recipe page: the call, and on success the list and the offline
/// copy kept on the device (docs/features/added-recipes.md). Scoped like <see cref="RecipeApi"/>.
/// </summary>
public sealed class AddedRecipes(RecipeApi recipes, RecipeListStore list, RecipeCopies copies)
{
    /// <summary>
    /// Adds the recipe to the member's own recipes, or removes it. Returns the API's result: on anything but Ok nothing on the
    /// device changed, so the page puts its state back. After an add the recipe is on the start screen at once, and its copy
    /// follows; after a removal it leaves the start screen with the next fresh list, unless it is pinned or a groupmate's.
    /// </summary>
    /// <param name="source">The recipe as the API sent it.</param>
    /// <param name="shownName">The name the page shows: the translated name, or the original.</param>
    public async Task<ApiResult<bool>> SetAsync(RecipeDetails source, string shownName, bool add)
    {
        var result = await (add ? recipes.AddAsync(source.Id) : recipes.RemoveAddAsync(source.Id));
        if (result.Outcome != ApiOutcome.Ok)
            return result;

        if (add)
        {
            list.AddIfMissing(Summary(source, shownName, DateTime.UtcNow, pinnedAt: null));
        }

        await copies.KeepAddedAsync(source.Id, add);
        if (add)
        {
            _ = copies.SyncAsync();
        }

        return result;
    }

    /// <summary>
    /// The recipe as a list entry, for a recipe that joins the start screen by an add or a pin (the recipe page calls it for both).
    /// <see cref="RecipeDetails"/> has no publish time: <paramref name="listedAt"/> stands in until the fresh list
    /// replaces the entry. The name is the original, with the translated one beside it, as the list carries it.
    /// </summary>
    public static RecipeSummary Summary(RecipeDetails source, string shownName, DateTime listedAt, DateTime? pinnedAt) =>
        new(source.Id, source.Name, source.Types, source.ReadyInMinutes, source.AuthorName, source.IsDraft, source.IsMine,
            PhotoName: (source.BoxPhoto ?? source.DishPhoto)?.Name, ListedAt: listedAt, PinnedAt: pinnedAt,
            Language: source.Language, TranslatedName: shownName != source.Name ? shownName : null, Version: source.Version,
            ContentStamp: source.ContentStamp, DishPhotoName: source.DishPhoto?.Name, DishPhotoWidth: source.DishPhoto?.Width ?? 0, DishPhotoHeight: source.DishPhoto?.Height ?? 0,
            Seasons: source.Seasons, RatingAverage: source.Ratings?.WouldMakeAgainAverage, RatingCount: source.Ratings?.Count ?? 0,
            NotesStamp: PersonalNoteRules.Stamp(source.Notes), Style: source.Style, Spice: source.Spice, SourceKind: source.SourceKind);
}
