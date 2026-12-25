using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RSipe.App.AtHome;
using RSipe.App.Groups;
using RSipe.App.Offers;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// The cooked marks of recipes (docs/features/cooked-meals.md): who ate a recipe on which day, one row per person,
/// recipe and day. A member marks themselves and the people who share an accepted group with them, and only while
/// those people's "Remember what I ate" switch is on. The rows serve the week plan's tick, the "Suggested" order, the
/// "Last cooked" filter, the days on which the sheet starts At home at 0, and the Statistics page
/// (docs/features/statistics.md), which gets sums and recipes only, never who ate or a day. No read here says who ate. See <see cref="CookedAudience"/>
/// for who counts as eating. A save can take what was used off the At home list (<see cref="AtHomeTakeOff"/>), in
/// the same transaction.
/// </summary>
public sealed class CookedOrchestrator(RSipeDbContext database, TimeProvider clock, AtHomeTakes takes,
    OfferSavings savings, ILogger<CookedOrchestrator> logger)
{
    /// <summary>
    /// The people the caller can mark on the recipe, for the Cooked sheet: the caller and the people of the
    /// <c>eating</c> pick, each with their "Remember what I ate" switch. Null for a recipe the caller may not see or
    /// a pick the caller may not make.
    /// </summary>
    public async Task<CookedPerson[]?> PeopleAsync(int id, int me, EatingPick? pick, CancellationToken cancellationToken)
    {
        if (!await RecipeVisibility.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id, cancellationToken))
            return null;
        return await CookedAudience.ReadPeopleAsync(database, me, pick, cancellationToken);
    }

    /// <summary>
    /// The days of the sheet on which someone who shares the caller's At home list has the recipe marked as cooked:
    /// a member of the default group, or the caller alone without one. Null for a recipe the caller may not see.
    /// </summary>
    public async Task<DateOnly[]?> MarkedDaysAsync(int id, int me, CancellationToken cancellationToken)
    {
        if (!await RecipeVisibility.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id, cancellationToken))
            return null;
        var group = await AtHomeOrchestrator.DefaultListAsync(database, me, cancellationToken);
        int[] sharing = group is { } shared ? [me, .. await CookedAudience.AcceptedMembersAsync(database, shared, me, cancellationToken)] : [me];
        var from = CookedRules.EarliestPick(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)).AddDays(-CookedRules.RoomDays);
        return await database.CookedMeals.AsNoTracking()
            .Where(row => row.RecipeId == id && row.Day >= from && sharing.Contains(row.UserId))
            .Select(row => row.Day)
            .Distinct()
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>
    /// Marks the recipe as cooked for the people of <paramref name="save"/>, on its day. A row that is already there
    /// stays and is not counted as added. Ok gives the ids of the rows this save added, so Undo removes exactly those.
    /// NotFound for a recipe the caller may not see, a person who is not the caller or an accepted groupmate, or a
    /// person whose switch is off: an unknown id, and nothing is saved. Invalid for a day outside the
    /// window of <see cref="CookedRules"/>, nobody ticked, a body without its people, or a use that takes less than one
    /// pack or more than the sheet showed. Stale when an At home item of the save changed since the sheet showed it:
    /// nothing is saved then, neither the marks nor the list.
    /// </summary>
    public async Task<(RecipeOutcome Outcome, CookedSaved? Saved)> SaveAsync(int id, CookedSave save, int me, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        // A body without its people gives null here: the JSON reader does not enforce the non-nullable parameter,
        // as FoodRulesRules.Check says for its own lists.
        if (save.People is null)
            return (RecipeOutcome.Invalid, null);
        var people = save.People.Distinct().ToArray();
        if (people.Length == 0 || !CookedRules.Allows(save.Day, today))
            return (RecipeOutcome.Invalid, null);
        var used = save.Used ?? [];
        if (used.Count > AtHomeRules.RowsMax || used.Any(use => use is null || use.Take < 1 || use.Take > use.Had))
            return (RecipeOutcome.Invalid, null);

        // Before the write transaction, so the database's write lock is not held while the offers are read. A refused
        // save drops the amount with the rest.
        var savedCents = await SavedCentsAsync(id, me, people, save.Day, cancellationToken);

        // BEGIN IMMEDIATE, as the ratings save: of two saves the second waits and finds the first one's rows, and a
        // save that runs while the "Remember what I ate" switch goes off either stores before the delete or sees the
        // switch off and refuses.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (!await RecipeVisibility.Visible(database.Recipes, me).AnyAsync(recipe => recipe.Id == id, cancellationToken))
            return (RecipeOutcome.NotFound, null);

        var groupmates = (await GroupmateIds.Of(database, me).ToListAsync(cancellationToken)).ToHashSet();
        var found = await database.Users.AsNoTracking()
            .Where(user => people.Contains(user.Id))
            .Select(user => new { user.Id, user.RememberWhatIAte })
            .ToListAsync(cancellationToken);
        if (found.Count != people.Length
            || found.Any(person => !person.RememberWhatIAte || person.Id != me && !groupmates.Contains(person.Id)))
        {
            return (RecipeOutcome.NotFound, null);
        }

        var existing = (await database.CookedMeals.AsNoTracking()
                .Where(row => row.RecipeId == id && row.Day == save.Day && people.Contains(row.UserId))
                .Select(row => row.UserId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var rows = people.Where(person => !existing.Contains(person))
            .Select(person => new CookedMeal { RecipeId = id, UserId = person, Day = save.Day, SavedCents = savedCents })
            .ToArray();
        database.CookedMeals.AddRange(rows);
        await database.SaveChangesAsync(cancellationToken);
        AtHomeTake? take = null;
        if (used.Count > 0)
        {
            // Leaving without the commit rolls the marks back too.
            take = await AtHomeTakeOff.TakeAsync(database, me, used, cancellationToken);
            if (take is null)
                return (RecipeOutcome.Stale, null);
        }

        await transaction.CommitAsync(cancellationToken);
        return (RecipeOutcome.Ok, new CookedSaved([.. rows.Select(row => row.Id)], take is null ? null : takes.Add(take)));
    }

    // The euros off with offers, for the Statistics page. It is an estimate beside the mark, so nothing that goes wrong
    // here may stop the save: it counts as 0 then. The log names neither the recipe nor a person.
    private async Task<int> SavedCentsAsync(int id, int me, int[] people, DateOnly day, CancellationToken cancellationToken)
    {
        try
        {
            return await savings.CentsAsync(id, me, people, day, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("Cooked: the euros off could not be worked out: {Error}", exception.GetType().Name);
            return 0;
        }
    }

    /// <summary>
    /// Removes the rows of an earlier save, for Undo, and puts what it took off At home back, in one transaction. Only
    /// rows of the recipe that belong to the caller or to an accepted groupmate go: anyone in the group may undo, as any
    /// member may change a group's planned meal. Rows already gone, or of someone else, change nothing, and the answer
    /// is the same. False when not all of At home could be put back: <paramref name="taken"/> is not held
    /// (<see cref="AtHomeTakes"/>), the member left the group, or an ingredient is gone. The rows still go.
    /// </summary>
    public async Task<bool> UndoAsync(int id, int me, IReadOnlyList<int> rows, Guid? taken, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var groupmates = (await GroupmateIds.Of(database, me).ToListAsync(cancellationToken)).ToHashSet();
        groupmates.Add(me);
        await database.CookedMeals
            .Where(row => rows.Contains(row.Id) && row.RecipeId == id && groupmates.Contains(row.UserId))
            .ExecuteDeleteAsync(cancellationToken);

        AtHomeTake? take = null;
        var known = taken is not { } held || takes.TryClaim(held, me, out take);
        var saved = false;
        try
        {
            if (take is not null)
            {
                known = await AtHomeTakeOff.PutBackAsync(database, take, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            saved = true;
        }
        finally
        {
            if (!saved && take is not null)
            {
                takes.Release(taken!.Value);
            }
        }

        return known;
    }
}
