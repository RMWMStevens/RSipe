using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.AtHome;

/// <summary>
/// The At home side of a Cooked save and its Undo (docs/features/cooked-meals.md). Both run inside the caller's
/// transaction, so the list changes together with the cooked marks or not at all.
/// </summary>
internal static class AtHomeTakeOff
{
    /// <summary>
    /// Takes the packs of <paramref name="used"/> off the member's list. Returns <see langword="null"/> when a row is
    /// not on that list or holds another ingredient, pack or number than the sheet showed: the caller rolls back.
    /// </summary>
    public static async Task<AtHomeTake?> TakeAsync(RSipeDbContext database, int me, IReadOnlyList<CookedUse> used, CancellationToken cancellationToken)
    {
        var group = await AtHomeOrchestrator.DefaultListAsync(database, me, cancellationToken);
        var rows = new List<(AtHomeRow, int)>(used.Count);
        foreach (var use in used)
        {
            int? amount = use.Pack?.Amount;
            Unit? unit = use.Pack?.Unit;
            var row = await AtHomeOrchestrator.ListOf(database, me, group).AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == use.ItemId && row.IngredientId == use.IngredientId && row.Count == use.Had
                    && row.PackAmount == amount && row.PackUnit == unit, cancellationToken);
            if (row is null)
            {
                return null;
            }

            var one = database.AtHomeItems.Where(candidate => candidate.Id == row.Id);
            if (use.Take == row.Count)
            {
                await one.ExecuteDeleteAsync(cancellationToken);
            }
            else
            {
                await one.ExecuteUpdateAsync(set => set.SetProperty(candidate => candidate.Count, candidate => candidate.Count - use.Take), cancellationToken);
            }

            rows.Add((row, use.Take));
        }

        return new AtHomeTake(me, group, rows);
    }

    /// <summary>
    /// Puts the packs back: on the row they came from, else on an equal row, else on a new one with the old row's
    /// place in the list. The list's caps don't hold for an Undo. Returns <see langword="false"/> when not everything
    /// can go back: the member is out of the group, or an ingredient is not in the catalogue.
    /// </summary>
    public static async Task<bool> PutBackAsync(RSipeDbContext database, AtHomeTake take, CancellationToken cancellationToken)
    {
        if (take.Group is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, take.Me, cancellationToken))
        {
            return false;
        }

        var all = true;
        foreach (var (row, packs) in take.Rows)
        {
            if (!await database.Ingredients.AnyAsync(ingredient => ingredient.Id == row.IngredientId, cancellationToken))
            {
                all = false;
                continue;
            }

            var same = await AtHomeOrchestrator.ListOf(database, take.Me, take.Group)
                .Where(other => other.IngredientId == row.IngredientId && other.PackAmount == row.PackAmount
                    && other.PackUnit == row.PackUnit && other.InFreezer == row.InFreezer)
                .OrderByDescending(other => other.Id == row.Id)
                .Select(other => (int?)other.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (same is { } id)
            {
                await database.AtHomeItems.Where(other => other.Id == id)
                    .ExecuteUpdateAsync(set => set.SetProperty(other => other.Count, other => other.Count + packs), cancellationToken);
                continue;
            }

            database.AtHomeItems.Add(new AtHomeRow
            {
                GroupId = row.GroupId,
                OwnerId = row.OwnerId,
                IngredientId = row.IngredientId,
                Count = packs,
                PackAmount = row.PackAmount,
                PackUnit = row.PackUnit,
                InFreezer = row.InFreezer,
                CreatedAt = row.CreatedAt,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        return all;
    }
}
