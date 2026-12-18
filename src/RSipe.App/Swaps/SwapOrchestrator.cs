using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Swaps;

namespace RSipe.App.Swaps;

/// <summary>
/// The swaps of the catalogue. Every member reads them, and the admin keeps them: the endpoints check the role. The swaps
/// of one ingredient keep their order in <see cref="IngredientSwap.Position"/>, which counts from 0 without gaps.
/// </summary>
public sealed class SwapOrchestrator(RSipeDbContext database)
{
    /// <summary>Returns every swap, by the ingredient it replaces, and for each ingredient in its order.</summary>
    public async Task<CatalogueSwap[]> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await database.IngredientSwaps.AsNoTracking().OrderBy(swap => swap.FromIngredientId).ThenBy(swap => swap.Position).ToListAsync(cancellationToken);
        return await NamedAsync(rows, cancellationToken);
    }

    /// <summary>Adds a swap at the end of its ingredient's swaps. Returns the swap, or the rule the save breaks.</summary>
    public async Task<SwapResult> AddAsync(SwapSave save, CancellationToken cancellationToken)
    {
        if (SwapRules.Check(save) is { } problem)
            return SwapResult.Rejected(problem);

        var checkedIds = await database.Ingredients.AsNoTracking()
            .Where(ingredient => ingredient.LabelsVerified && (ingredient.Id == save.FromIngredientId || ingredient.Id == save.ToIngredientId))
            .CountAsync(cancellationToken);
        if (checkedIds != 2)
            return SwapResult.Rejected(SwapProblem.UnknownIngredient);

        var same = database.IngredientSwaps.Where(swap => swap.FromIngredientId == save.FromIngredientId);
        if (await same.AnyAsync(swap => swap.ToIngredientId == save.ToIngredientId, cancellationToken))
            return SwapResult.Rejected(SwapProblem.Duplicate);

        var row = new IngredientSwap
        {
            FromIngredientId = save.FromIngredientId,
            ToIngredientId = save.ToIngredientId,
            Factor = save.Factor,
            Unit = save.Unit,
            TipNl = SwapRules.Stored(save.TipNl),
            TipEn = SwapRules.Stored(save.TipEn),
            Position = await same.CountAsync(cancellationToken),
        };
        database.IngredientSwaps.Add(row);
        await database.SaveChangesAsync(cancellationToken);
        return SwapResult.Done((await NamedAsync([row], cancellationToken))[0]);
    }

    /// <summary>Changes the factor, the unit and the tips of a swap. Returns the swap, <see cref="SwapResult.Missing"/> when it is not there, or the rule the change breaks.</summary>
    public async Task<SwapResult> ChangeAsync(int id, SwapChange change, CancellationToken cancellationToken)
    {
        if (SwapRules.Check(change) is { } problem)
            return SwapResult.Rejected(problem);

        var row = await database.IngredientSwaps.FirstOrDefaultAsync(swap => swap.Id == id, cancellationToken);
        if (row is null)
            return SwapResult.Missing;

        row.Factor = change.Factor;
        row.Unit = change.Unit;
        row.TipNl = SwapRules.Stored(change.TipNl);
        row.TipEn = SwapRules.Stored(change.TipEn);
        await database.SaveChangesAsync(cancellationToken);
        return SwapResult.Done((await NamedAsync([row], cancellationToken))[0]);
    }

    /// <summary>Removes a swap and closes the gap in its ingredient's order. Returns <see langword="false"/> when it is not there.</summary>
    public async Task<bool> RemoveAsync(int id, CancellationToken cancellationToken)
    {
        var row = await database.IngredientSwaps.FirstOrDefaultAsync(swap => swap.Id == id, cancellationToken);
        if (row is null)
            return false;

        database.IngredientSwaps.Remove(row);
        var rest = await database.IngredientSwaps.Where(swap => swap.FromIngredientId == row.FromIngredientId && swap.Id != id).OrderBy(swap => swap.Position).ToListAsync(cancellationToken);
        Renumber(rest);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Moves a swap one place earlier or later among the swaps of its ingredient. At the first or last place nothing moves.
    /// Returns <see langword="false"/> when the swap is not there.
    /// </summary>
    public async Task<bool> MoveAsync(int id, bool up, CancellationToken cancellationToken)
    {
        var row = await database.IngredientSwaps.AsNoTracking().FirstOrDefaultAsync(swap => swap.Id == id, cancellationToken);
        if (row is null)
            return false;

        var all = await database.IngredientSwaps.Where(swap => swap.FromIngredientId == row.FromIngredientId).OrderBy(swap => swap.Position).ThenBy(swap => swap.Id).ToListAsync(cancellationToken);
        var at = all.FindIndex(swap => swap.Id == id);
        var to = up ? at - 1 : at + 1;
        if (to >= 0 && to < all.Count)
        {
            (all[at], all[to]) = (all[to], all[at]);
        }

        Renumber(all);
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static void Renumber(List<IngredientSwap> ordered)
    {
        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index].Position = index;
        }
    }

    private async Task<CatalogueSwap[]> NamedAsync(IReadOnlyList<IngredientSwap> rows, CancellationToken cancellationToken)
    {
        var ids = rows.SelectMany(swap => new[] { swap.FromIngredientId, swap.ToIngredientId }).Distinct().ToList();
        var ingredients = (await database.Ingredients.AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken))
            .ToDictionary(ingredient => ingredient.Id);
        return [.. rows.Select(swap =>
        {
            var to = ingredients[swap.ToIngredientId];
            return new CatalogueSwap(
                swap.Id, RecipeMapping.NameOf(ingredients[swap.FromIngredientId]), RecipeMapping.NameWithNutritionOf(to), swap.Factor, swap.Unit, swap.TipNl, swap.TipEn,
                to.Section, to.IsStaple == true, RecipeMapping.PackOf(to));
        })];
    }
}
