using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.App.Hosting;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.App.AtHome;

/// <summary>
/// The At home list behind the API. The list is the member's default group's, or their own without one; a
/// supplied group is open to the members who accepted it, and anyone else, an invited person included, gets
/// <see cref="AtHomeOutcome.NotFound"/>, as for a group. Any accepted member may change the group's list.
/// A log line names ids only, never what someone has at home. See docs/features/at-home.md.
/// </summary>
public sealed class AtHomeOrchestrator(RSipeDbContext database, TimeProvider clock, AtHomeRemovals removals, ILogger<AtHomeOrchestrator> logger)
{
    /// <summary>
    /// The list the caller gets: the supplied group's when they accepted it, else their default group's, else
    /// their own. Returns <see langword="null"/> for a supplied group the caller is not in.
    /// </summary>
    public async Task<AtHomeList?> ListAsync(int me, int? groupId, CancellationToken cancellationToken)
    {
        var (ok, group) = await ResolveListAsync(me, groupId, cancellationToken);
        if (!ok)
        {
            return null;
        }

        var rows = await ListOf(me, group).AsNoTracking().OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.IngredientId).OfType<int>().Distinct().ToArray();
        var names = await database.Ingredients.AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id))
            .Select(RecipeMapping.NameExpression).ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        var groupName = group is null
            ? null
            : await database.Groups.AsNoTracking().Where(row => row.Id == group).Select(row => row.Name).SingleAsync(cancellationToken);
        return new AtHomeList(group, groupName, [.. rows.Select(row => ToItem(row, names.GetValueOrDefault(row.IngredientId ?? 0)))]);
    }

    /// <summary>
    /// The days the items of the caller's list are planned on, in the <see cref="AtHomeRules.PlannedDays"/> days from
    /// today, today included, in the week plan of the list's group, or in "Only me" for the caller's own list. An ingredient is planned on
    /// the cooking day of a meal whose published recipe uses it, a ready-to-eat item on a day it was put on and not yet
    /// eaten. An item that is not planned is left out.
    /// </summary>
    public async Task<AtHomePlanned[]> PlannedAsync(int me, CancellationToken cancellationToken)
    {
        var group = await DefaultListAsync(database, me, cancellationToken);
        var rows = await ListOf(me, group).AsNoTracking()
            .Select(row => new { row.Id, row.IngredientId, row.Name })
            .ToListAsync(cancellationToken);
        var from = AmsterdamTime.Today(clock);
        var to = from.AddDays(AtHomeRules.PlannedDays - 1);

        var ids = rows.Select(row => row.IngredientId).OfType<int>().Distinct().ToList();
        var meals = database.PlannedMeals.AsNoTracking()
            .Where(meal => (group == null ? meal.OwnerId == me : meal.GroupId == group) && meal.Day >= from && meal.Day <= to);
        var published = RecipeVisibility.Visible(database.Recipes, me).Where(recipe => recipe.PublishedAt != null);
        var cooked = await (
            from meal in meals
            join recipe in published on meal.RecipeId equals recipe.Id
            from line in recipe.Ingredients
            where ids.Contains(line.IngredientId)
            select new { meal.Day, line.IngredientId }).ToListAsync(cancellationToken);
        var ready = await database.DayEntries.AsNoTracking()
            .Where(entry => (group == null ? entry.OwnerId == me : entry.GroupId == group)
                && entry.Day >= from && entry.Day <= to && entry.Count != null && entry.Taken == null)
            .Select(entry => new { entry.Day, entry.Text })
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(row => new AtHomePlanned(row.Id,
                [
                    .. (row.IngredientId is { } id
                            ? cooked.Where(meal => meal.IngredientId == id).Select(meal => meal.Day)
                            : ready.Where(entry => string.Equals(entry.Text, row.Name, StringComparison.OrdinalIgnoreCase)).Select(entry => entry.Day))
                        .Distinct().Order(),
                ]))
                .Where(planned => planned.Days.Length > 0),
        ];
    }

    /// <summary>
    /// Adds an item to the list, <see cref="AtHomeAddRequest.Count"/> packs at once. The same ingredient with the
    /// same pack size and freezer tick raises the count of the row that is there by that many, and so does the same
    /// ready-to-eat name, capitals aside; another size or tick is a row of its own. A full list or a count at its
    /// maximum is refused. An edit by another member between the read and the raise puts the add on a row of its own.
    /// </summary>
    public async Task<AtHomeResult> AddAsync(int me, int? groupId, AtHomeAddRequest request, CancellationToken cancellationToken)
    {
        var (ok, group) = await ResolveListAsync(me, groupId, cancellationToken);
        if (!ok)
        {
            return AtHomeResult.NotFound;
        }

        if (AtHomeRules.Problem(request) is { } error)
        {
            return AtHomeResult.Invalid(error);
        }

        int? ingredientId = request.IngredientId is > 0 ? request.IngredientId : null;
        var name = ingredientId is null ? GroupRules.Clean(request.Name) : null;
        var inFreezer = ingredientId is not null && request.InFreezer;
        var list = ListOf(me, group);
        // The answer holds the ingredient's names, so the caller must see it, or the list must hold it already, or
        // have held it just now: an Undo after the cross.
        if (ingredientId is { } id
            && !await RecipeOrchestrator.VisibleIngredients(database, me).AnyAsync(ingredient => ingredient.Id == id, cancellationToken)
            && !await list.AnyAsync(row => row.IngredientId == id, cancellationToken)
            && !(removals.Holds(group, me, id) && await database.Ingredients.AnyAsync(ingredient => ingredient.Id == id, cancellationToken)))
        {
            return AtHomeResult.Invalid(new RuleError("ingredientId", RecipeRule.UnknownValue));
        }

        AtHomeRow? existing;
        if (ingredientId is { } ingredient)
        {
            existing = await list.AsNoTracking().FirstOrDefaultAsync(row => row.IngredientId == ingredient
                && row.PackAmount == request.PackAmount && row.PackUnit == request.PackUnit && row.InFreezer == inFreezer, cancellationToken);
        }
        else
        {
            // Capitals aside: a list holds at most RowsMax rows, so the comparison runs in memory.
            var ready = await list.AsNoTracking().Where(row => row.IngredientId == null).ToListAsync(cancellationToken);
            existing = ready.FirstOrDefault(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        if (existing is not null)
        {
            // The raise in one statement, so a step by another member in between cannot lose a count. The pack
            // size and tick stand in the WHERE too, as in the match above, so the count lands only on a row
            // that matches the request.
            var raise = list.Where(row => row.Id == existing.Id && row.Count <= AtHomeRules.CountMax - request.Count);
            if (ingredientId is not null)
            {
                raise = raise.Where(row => row.PackAmount == request.PackAmount && row.PackUnit == request.PackUnit && row.InFreezer == inFreezer);
            }

            var raised = await raise.ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, row => row.Count + request.Count), cancellationToken);
            if (raised == 1)
            {
                logger.LogInformation("At home item {ItemId} raised by user {UserId}", existing.Id, me);
                return await ReadBackAsync(list.Where(row => row.Id == existing.Id), cancellationToken);
            }

            // Re-read the row: with the requested pack and tick, only the count stood in the way; with another
            // pack or tick, or gone, the add goes on as a new row below.
            var current = await list.AsNoTracking().FirstOrDefaultAsync(row => row.Id == existing.Id, cancellationToken);
            if (current is not null && (ingredientId is null ||
                current.PackAmount == request.PackAmount && current.PackUnit == request.PackUnit && current.InFreezer == inFreezer))
            {
                return AtHomeResult.Invalid(new RuleError("count", RecipeRule.TooMany));
            }
        }

        if (await list.CountAsync(cancellationToken) >= AtHomeRules.RowsMax)
        {
            return AtHomeResult.Full;
        }

        var row = new AtHomeRow
        {
            GroupId = group,
            OwnerId = group is null ? me : null,
            IngredientId = ingredientId,
            Name = name,
            Count = request.Count,
            PackAmount = request.PackAmount,
            PackUnit = request.PackUnit,
            InFreezer = inFreezer,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        database.AtHomeItems.Add(row);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("At home item {ItemId} added by user {UserId}", row.Id, me);
        return new AtHomeResult(AtHomeOutcome.Created, await ToItemAsync(row, cancellationToken));
    }

    /// <summary>
    /// Applies one step of one pack to an item, in one statement, so two members who tap at the same moment
    /// both count. One pack less on the last pack takes the row off the list; the result then carries no item.
    /// </summary>
    public async Task<AtHomeResult> StepAsync(int me, int? groupId, int id, AtHomeStepRequest request, CancellationToken cancellationToken)
    {
        var (ok, group) = await ResolveListAsync(me, groupId, cancellationToken);
        if (!ok)
        {
            return AtHomeResult.NotFound;
        }

        if (AtHomeRules.Problem(request) is { } error)
        {
            return AtHomeResult.Invalid(error);
        }

        var owned = ListOf(me, group).Where(row => row.Id == id);
        // The maximum holds for a step up only: a row above it (the admin's replace adds counts) can still go down.
        var stepped = await owned
            .Where(row => row.Count + request.Delta >= 1 && (request.Delta < 0 || row.Count < AtHomeRules.CountMax))
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, row => row.Count + request.Delta), cancellationToken);
        if (stepped == 1)
        {
            logger.LogInformation("At home item {ItemId} stepped by user {UserId}", id, me);
            return await ReadBackAsync(owned, cancellationToken);
        }

        if (request.Delta < 0 && await TakeOffAsync(owned.Where(row => row.Count == 1), me, group, cancellationToken))
        {
            logger.LogInformation("At home item {ItemId} taken off by a step of user {UserId}", id, me);
            return new AtHomeResult(AtHomeOutcome.Ok);
        }

        return await owned.AsNoTracking().AnyAsync(cancellationToken)
            ? AtHomeResult.Invalid(new RuleError("count", RecipeRule.TooMany))
            : AtHomeResult.NotFound;
    }

    /// <summary>
    /// Changes an item's pack size and freezer tick. A ready-to-eat item has neither, so the change is refused
    /// for one. When the change makes the item equal to another row, the two become one and their counts add up.
    /// </summary>
    public async Task<AtHomeResult> UpdateAsync(int me, int? groupId, int id, AtHomeUpdateRequest request, CancellationToken cancellationToken)
    {
        var (ok, group) = await ResolveListAsync(me, groupId, cancellationToken);
        if (!ok)
        {
            return AtHomeResult.NotFound;
        }

        if (AtHomeRules.Problem(request) is { } error)
        {
            return AtHomeResult.Invalid(error);
        }

        var list = ListOf(me, group);
        var row = await list.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (row is null)
        {
            return AtHomeResult.NotFound;
        }

        if (row.IngredientId is null)
        {
            return AtHomeResult.Invalid(new RuleError("name", RecipeRule.UnknownValue));
        }

        var twin = await list.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id != id && candidate.IngredientId == row.IngredientId
            && candidate.PackAmount == request.PackAmount && candidate.PackUnit == request.PackUnit && candidate.InFreezer == request.InFreezer, cancellationToken);
        if (twin is not null)
        {
            if (twin.Count + row.Count > AtHomeRules.CountMax)
            {
                return AtHomeResult.Invalid(new RuleError("count", RecipeRule.TooMany));
            }

            // The raise and the delete in one transaction, so a change by another member in between loses nothing.
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            // As for an add, the pack size and tick stand in the WHERE, so the counts add up only on a row that
            // still is the one the change asks for.
            var raised = await list.Where(candidate => candidate.Id == twin.Id && candidate.Count <= AtHomeRules.CountMax - row.Count
                    && candidate.PackAmount == request.PackAmount && candidate.PackUnit == request.PackUnit && candidate.InFreezer == request.InFreezer)
                .ExecuteUpdateAsync(set => set.SetProperty(candidate => candidate.Count, candidate => candidate.Count + row.Count), cancellationToken);
            var removed = raised == 1
                ? await list.Where(candidate => candidate.Id == id && candidate.Count == row.Count).ExecuteDeleteAsync(cancellationToken)
                : 0;
            if (raised == 1 && removed == 1)
            {
                await transaction.CommitAsync(cancellationToken);
                logger.LogInformation("At home item {ItemId} merged into {TwinId} by user {UserId}", id, twin.Id, me);
                return await ReadBackAsync(list.Where(candidate => candidate.Id == twin.Id), cancellationToken);
            }

            // Another member changed one of the rows in between: the transaction rolls back, and the member tries again.
            return await list.AsNoTracking().AnyAsync(candidate => candidate.Id == id, cancellationToken)
                ? AtHomeResult.Invalid(new RuleError("count", RecipeRule.TooMany))
                : AtHomeResult.NotFound;
        }

        // The change in one statement, so a step by another member in between is not overwritten.
        var changed = await list.Where(candidate => candidate.Id == id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(candidate => candidate.PackAmount, request.PackAmount)
                .SetProperty(candidate => candidate.PackUnit, request.PackUnit)
                .SetProperty(candidate => candidate.InFreezer, request.InFreezer), cancellationToken);
        if (changed == 0)
        {
            return AtHomeResult.NotFound;
        }

        logger.LogInformation("At home item {ItemId} changed by user {UserId}", id, me);
        return await ReadBackAsync(list.Where(candidate => candidate.Id == id), cancellationToken);
    }

    public async Task<AtHomeOutcome> DeleteAsync(int me, int? groupId, int id, CancellationToken cancellationToken)
    {
        var (ok, group) = await ResolveListAsync(me, groupId, cancellationToken);
        if (!ok)
        {
            return AtHomeOutcome.NotFound;
        }

        if (!await TakeOffAsync(ListOf(me, group).Where(row => row.Id == id), me, group, cancellationToken))
        {
            return AtHomeOutcome.NotFound;
        }

        logger.LogInformation("At home item {ItemId} deleted by user {UserId}", id, me);
        return AtHomeOutcome.Ok;
    }

    /// <summary>Deletes a member's own list, for a member who leaves the app: their row stays, so the database's cascade does not do it.</summary>
    internal static Task<int> DeleteOwnListAsync(RSipeDbContext database, int userId, CancellationToken cancellationToken) =>
        database.AtHomeItems.Where(row => row.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);

    // The group whose list the caller gets, or null for their own. False when a supplied group is not theirs.
    private async Task<(bool Ok, int? Group)> ResolveListAsync(int me, int? groupId, CancellationToken cancellationToken)
    {
        if (groupId is { } group)
        {
            return (await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken), group);
        }

        return (true, await DefaultListAsync(database, me, cancellationToken));
    }

    /// <summary>The group whose list is the member's when they name none: their default group, else <see langword="null"/> for their own.</summary>
    internal static async Task<int?> DefaultListAsync(RSipeDbContext database, int me, CancellationToken cancellationToken)
    {
        var own = await database.Users.AsNoTracking().Where(user => user.Id == me).Select(user => user.DefaultGroupId).SingleAsync(cancellationToken);
        return own is { } defaultGroup && await GroupOrchestrator.IsMemberAsync(database, defaultGroup, me, cancellationToken)
            ? defaultGroup
            : null;
    }

    // Takes the one row off its list and records its ingredient for the Undo. False when it was gone.
    private async Task<bool> TakeOffAsync(IQueryable<AtHomeRow> row, int me, int? group, CancellationToken cancellationToken)
    {
        var ingredient = await row.Select(taken => taken.IngredientId).FirstOrDefaultAsync(cancellationToken);
        if (await row.ExecuteDeleteAsync(cancellationToken) != 1)
        {
            return false;
        }

        if (ingredient is { } id)
        {
            removals.Add(group, me, id);
        }

        return true;
    }

    /// <summary>The rows of one list: a group's, or the member's own with a null group.</summary>
    internal static IQueryable<AtHomeRow> ListOf(RSipeDbContext database, int me, int? group) =>
        database.AtHomeItems.Where(row => group == null ? row.OwnerId == me : row.GroupId == group);

    private IQueryable<AtHomeRow> ListOf(int me, int? group) => ListOf(database, me, group);

    // The answer after a write: the row as it now is, or NotFound when it is gone by then (another member's cross).
    private async Task<AtHomeResult> ReadBackAsync(IQueryable<AtHomeRow> written, CancellationToken cancellationToken) =>
        await written.AsNoTracking().SingleOrDefaultAsync(cancellationToken) is { } row
            ? new AtHomeResult(AtHomeOutcome.Ok, await ToItemAsync(row, cancellationToken))
            : AtHomeResult.NotFound;

    private async Task<AtHomeItem> ToItemAsync(AtHomeRow row, CancellationToken cancellationToken)
    {
        var ingredient = row.IngredientId is { } id
            ? await database.Ingredients.AsNoTracking().Where(candidate => candidate.Id == id).Select(RecipeMapping.NameExpression).SingleOrDefaultAsync(cancellationToken)
            : null;
        return ToItem(row, ingredient);
    }

    private static AtHomeItem ToItem(AtHomeRow row, IngredientName? ingredient) =>
        new(row.Id, ingredient, row.Name, row.Count,
            row.PackAmount is { } amount && row.PackUnit is { } unit ? new PackSize(amount, unit) : null,
            row.InFreezer);
}
