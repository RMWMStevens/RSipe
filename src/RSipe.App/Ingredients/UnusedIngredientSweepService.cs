using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Ingredients;

/// <summary>
/// Once a day, deletes the ingredients under "Not checked" that nothing uses: no line or change of a recipe or a contributed
/// variation, no food rule, group rule, swap, frozen tick, meal guest rule or At home row. A checked ingredient stays. No
/// <see cref="RemovedIngredient"/> record is written, so a later seed can add the name again; a record that pointed at a deleted
/// ingredient as its replacement points at nothing. See docs/features/admin-ingredients.md.
/// </summary>
public sealed class UnusedIngredientSweepService(IServiceScopeFactory scopes, ILogger<UnusedIngredientSweepService> logger) : DailySweepService
{
    /// <summary>Deletes the unused ingredients once, in one transaction. A failure is logged, not thrown.</summary>
    public override async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            // The transaction holds the write lock from its start, so no save can take one of these ingredients meanwhile.
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            var unused = await database.Ingredients
                .Where(ingredient => !ingredient.LabelsVerified
                    && !database.Set<RecipeIngredient>().Any(line => line.IngredientId == ingredient.Id)
                    && !database.Set<VariationChange>().Any(change => change.IngredientId == ingredient.Id)
                    && !database.Set<ContributionChange>().Any(change => change.IngredientId == ingredient.Id || change.WasIngredientId == ingredient.Id)
                    && !database.FoodRules.Any(rule => rule.IngredientId == ingredient.Id)
                    && !database.GroupFoodRules.Any(rule => rule.IngredientId == ingredient.Id)
                    && !database.IngredientSwaps.Any(swap => swap.FromIngredientId == ingredient.Id || swap.ToIngredientId == ingredient.Id)
                    && !database.PlannedMealFrozen.Any(tick => tick.IngredientId == ingredient.Id)
                    && !database.PlannedMealGuestIngredients.Any(guest => guest.IngredientId == ingredient.Id)
                    && !database.AtHomeItems.Any(row => row.IngredientId == ingredient.Id))
                .Select(ingredient => ingredient.Id)
                .ToArrayAsync(cancellationToken);
            if (unused.Length == 0)
                return;

            await database.RemovedIngredients.Where(removed => unused.Contains(removed.ReplacedById!.Value))
                .ExecuteUpdateAsync(set => set.SetProperty(removed => removed.ReplacedById, (int?)null), cancellationToken);
            var deleted = await database.Ingredients.Where(ingredient => unused.Contains(ingredient.Id)).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            logger.LogInformation("Ingredient sweep deleted {Ingredients} unused ingredients", deleted);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Ingredient sweep failed");
        }
    }
}
