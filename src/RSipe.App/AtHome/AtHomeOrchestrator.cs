using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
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
public sealed class AtHomeOrchestrator(RSipeDbContext database, TimeProvider clock, ILogger<AtHomeOrchestrator> logger)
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
    /// Adds an item to the list, <see cref="AtHomeAddRequest.Count"/> packs at once. The same ingredient with the
    /// same pack size and freezer tick raises the count of the row that is there by that many, and so does the same
    /// ready-to-eat name, capitals aside; another size or tick is a row of its own. A full list or a count at its
    /// maximum is refused.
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
        if (ingredientId is { } id && !await database.Ingredients.AsNoTracking().AnyAsync(ingredient => ingredient.Id == id, cancellationToken))
        {
            return AtHomeResult.Invalid(new RuleError("ingredientId", RecipeRule.UnknownValue));
        }

        var list = ListOf(me, group);
        AtHomeRow? existing;
        if (ingredientId is { } ingredient)
        {
            existing = await list.FirstOrDefaultAsync(row => row.IngredientId == ingredient
                && row.PackAmount == request.PackAmount && row.PackUnit == request.PackUnit && row.InFreezer == inFreezer, cancellationToken);
        }
        else
        {
            // Capitals aside: a list holds at most RowsMax rows, so the comparison runs in memory.
            var ready = await list.Where(row => row.IngredientId == null).ToListAsync(cancellationToken);
            existing = ready.FirstOrDefault(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        if (existing is not null)
        {
            if (existing.Count + request.Count > AtHomeRules.CountMax)
            {
                return AtHomeResult.Invalid(new RuleError("count", RecipeRule.TooMany));
            }

            existing.Count += request.Count;
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation("At home item {ItemId} raised by user {UserId}", existing.Id, me);
            return new AtHomeResult(AtHomeOutcome.Ok, await ToItemAsync(existing, cancellationToken));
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
        var stepped = await owned
            .Where(row => row.Count + request.Delta >= 1 && row.Count + request.Delta <= AtHomeRules.CountMax)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, row => row.Count + request.Delta), cancellationToken);
        if (stepped == 1)
        {
            var row = await owned.AsNoTracking().SingleAsync(cancellationToken);
            logger.LogInformation("At home item {ItemId} stepped by user {UserId}", id, me);
            return new AtHomeResult(AtHomeOutcome.Ok, await ToItemAsync(row, cancellationToken));
        }

        if (request.Delta < 0 && await owned.Where(row => row.Count == 1).ExecuteDeleteAsync(cancellationToken) == 1)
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
        var row = await list.FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (row is null)
        {
            return AtHomeResult.NotFound;
        }

        if (row.IngredientId is null)
        {
            return AtHomeResult.Invalid(new RuleError("name", RecipeRule.UnknownValue));
        }

        var twin = await list.FirstOrDefaultAsync(candidate => candidate.Id != id && candidate.IngredientId == row.IngredientId
            && candidate.PackAmount == request.PackAmount && candidate.PackUnit == request.PackUnit && candidate.InFreezer == request.InFreezer, cancellationToken);
        if (twin is not null)
        {
            if (twin.Count + row.Count > AtHomeRules.CountMax)
            {
                return AtHomeResult.Invalid(new RuleError("count", RecipeRule.TooMany));
            }

            twin.Count += row.Count;
            database.AtHomeItems.Remove(row);
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation("At home item {ItemId} merged into {TwinId} by user {UserId}", id, twin.Id, me);
            return new AtHomeResult(AtHomeOutcome.Ok, await ToItemAsync(twin, cancellationToken));
        }

        row.PackAmount = request.PackAmount;
        row.PackUnit = request.PackUnit;
        row.InFreezer = request.InFreezer;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("At home item {ItemId} changed by user {UserId}", id, me);
        return new AtHomeResult(AtHomeOutcome.Ok, await ToItemAsync(row, cancellationToken));
    }

    public async Task<AtHomeOutcome> DeleteAsync(int me, int? groupId, int id, CancellationToken cancellationToken)
    {
        var (ok, group) = await ResolveListAsync(me, groupId, cancellationToken);
        if (!ok)
        {
            return AtHomeOutcome.NotFound;
        }

        var removed = await ListOf(me, group).Where(row => row.Id == id).ExecuteDeleteAsync(cancellationToken);
        if (removed == 0)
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

        var own = await database.Users.AsNoTracking().Where(user => user.Id == me).Select(user => user.DefaultGroupId).SingleAsync(cancellationToken);
        return own is { } defaultGroup && await GroupOrchestrator.IsMemberAsync(database, defaultGroup, me, cancellationToken)
            ? (true, defaultGroup)
            : (true, null);
    }

    // The rows of one list: a group's, or the member's own with a null group.
    private IQueryable<AtHomeRow> ListOf(int me, int? group) =>
        database.AtHomeItems.Where(row => group == null ? row.OwnerId == me : row.GroupId == group);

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
