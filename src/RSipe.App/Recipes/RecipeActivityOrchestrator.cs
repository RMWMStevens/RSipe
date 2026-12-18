using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Recipes;

/// <summary>
/// What a member does with a recipe besides reading and writing it: opening its page (a view), pinning it
/// and adding it to their own recipes. Each needs a recipe the caller may see, and each row belongs to the caller alone. See docs/features/pins-and-views.md.
/// </summary>
public sealed class RecipeActivityOrchestrator(RSipeDbContext database, TimeProvider clock)
{
    /// <summary>
    /// Counts the caller's opening of the recipe page: one view per member, recipe and day (UTC). A second opening
    /// that day only moves the time of the last opening.
    /// </summary>
    public async Task<RecipeOutcome> CountViewAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await CanSeeAsync(id, me, cancellationToken))
            return RecipeOutcome.NotFound;

        var now = clock.GetUtcNow().UtcDateTime;
        var day = DateOnly.FromDateTime(now);
        var updated = await database.RecipeViews
            .Where(view => view.RecipeId == id && view.UserId == me && view.Day == day)
            .ExecuteUpdateAsync(set => set.SetProperty(view => view.LastOpenedAt, now), cancellationToken);
        if (updated > 0)
            return RecipeOutcome.Ok;

        // Two calls of the same member at the same moment: the unique index lets one row in, and that row is the
        // count. The recipe may also be gone between the check and the save; then nothing is stored.
        database.RecipeViews.Add(new RecipeView { RecipeId = id, UserId = me, Day = day, LastOpenedAt = now });
        await database.SaveIgnoringConstraintAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>Pins the recipe for the caller. A recipe that is pinned already stays as it is, with its time.</summary>
    public async Task<RecipeOutcome> PinAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await CanSeeAsync(id, me, cancellationToken))
            return RecipeOutcome.NotFound;

        if (await database.RecipePins.AnyAsync(pin => pin.RecipeId == id && pin.UserId == me, cancellationToken))
            return RecipeOutcome.Ok;

        // Same as a view: a second pin at the same moment, or a recipe gone since the check, stores nothing.
        database.RecipePins.Add(new RecipePin { RecipeId = id, UserId = me, PinnedAt = clock.GetUtcNow().UtcDateTime });
        await database.SaveIgnoringConstraintAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>
    /// Removes the caller's pin. It deletes only the caller's own row and gives the same answer when there is none,
    /// so a pin on a recipe the caller cannot see can still be removed.
    /// </summary>
    public Task UnpinAsync(int id, int me, CancellationToken cancellationToken) =>
        database.RecipePins.Where(pin => pin.RecipeId == id && pin.UserId == me).ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Adds someone else's recipe to the caller's own recipes. A recipe that is added already stays as it is, with its
    /// time. A recipe of the caller's own is refused: it is on their list already.
    /// </summary>
    public async Task<RecipeOutcome> AddAsync(int id, int me, CancellationToken cancellationToken)
    {
        var author = await RecipeVisibility.Visible(database.Recipes, me)
            .Where(recipe => recipe.Id == id)
            .Select(recipe => (int?)recipe.AuthorId)
            .SingleOrDefaultAsync(cancellationToken);
        if (author is null)
            return RecipeOutcome.NotFound;

        if (author == me)
            return RecipeOutcome.NotAllowed;

        if (await database.RecipeAdds.AnyAsync(add => add.RecipeId == id && add.UserId == me, cancellationToken))
            return RecipeOutcome.Ok;

        // Same as a pin: a second add at the same moment, or a recipe gone since the check, stores nothing.
        database.RecipeAdds.Add(new RecipeAdd { RecipeId = id, UserId = me, AddedAt = clock.GetUtcNow().UtcDateTime });
        await database.SaveIgnoringConstraintAsync(cancellationToken);
        return RecipeOutcome.Ok;
    }

    /// <summary>
    /// Removes the caller's add. It deletes only the caller's own row and gives the same answer when there is none.
    /// </summary>
    public Task RemoveAddAsync(int id, int me, CancellationToken cancellationToken) =>
        database.RecipeAdds.Where(add => add.RecipeId == id && add.UserId == me).ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Closes the caller's notes about ingredients the admin swapped in the recipe. It deletes only the caller's own rows and
    /// gives the same answer when there are none.
    /// </summary>
    public Task CloseReplacedAsync(int id, int me, CancellationToken cancellationToken) =>
        database.IngredientReplacements.Where(note => note.RecipeId == id && note.UserId == me).ExecuteDeleteAsync(cancellationToken);

    private Task<bool> CanSeeAsync(int id, int me, CancellationToken cancellationToken) =>
        RecipeVisibility.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id, cancellationToken);
}
