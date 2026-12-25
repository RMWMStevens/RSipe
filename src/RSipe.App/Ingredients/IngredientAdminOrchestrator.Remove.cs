using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Ingredients;

// Removing an ingredient: everything that points at it moves to the replacement in one transaction.
public sealed partial class IngredientAdminOrchestrator
{
    /// <summary>
    /// Removes an ingredient. Nothing may use it, or <paramref name="replaceWith"/> names the ingredient that takes its place:
    /// every line, change, food rule, tick and swap moves to it, its words in the steps become the replacement's, and each
    /// author gets a note. A rule, tick or swap that the replacement has already is not made twice. The names stay as a record
    /// of the removal (<see cref="RemovedIngredient"/>), and a name or id typed later finds the replacement.
    /// Returns <see cref="IngredientAdminResult.Missing"/> when the ingredient is not there, or the rules the call breaks.
    /// </summary>
    public async Task<IngredientAdminResult> RemoveAsync(int id, int? replaceWith, CancellationToken cancellationToken)
    {
        var old = await database.Ingredients.AsNoTracking().FirstOrDefaultAsync(ingredient => ingredient.Id == id, cancellationToken);
        if (old is null)
            return IngredientAdminResult.Missing;

        Ingredient? replacement = null;
        if (replaceWith is { } other)
        {
            replacement = other == id ? null : await database.Ingredients.AsNoTracking().FirstOrDefaultAsync(ingredient => ingredient.Id == other, cancellationToken);
            if (replacement is null)
                return IngredientAdminResult.Rejected("replaceWith", RecipeRule.UnknownValue);
        }

        var uses = await IngredientUses.FindAsync(database, id, null, cancellationToken);
        if (replacement is null && await NeedsReplacementAsync(id, uses.Count, cancellationToken))
            return IngredientAdminResult.Rejected("replaceWith", RecipeRule.Required);

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (replacement is not null)
        {
            await MoveToAsync(old, replacement, uses, cancellationToken);
        }

        database.RemovedIngredients.Add(new RemovedIngredient
        {
            OldId = id,
            NameNlNormalized = old.NameNlNormalized,
            NameEnNormalized = old.NameEnNormalized,
            ReplacedById = replacement?.Id,
            RemovedAt = clock.GetUtcNow().UtcDateTime,
        });
        await database.SaveChangesAsync(cancellationToken);
        await database.Ingredients.Where(ingredient => ingredient.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return IngredientAdminResult.Done();
    }

    private async Task MoveToAsync(Ingredient old, Ingredient replacement, IReadOnlyList<IngredientUse> uses, CancellationToken cancellationToken)
    {
        var (id, to) = (old.Id, replacement.Id);
        var recipes = uses.Select(use => use.RecipeId).Distinct().ToArray();

        // The notes first: they read the recipes and variations by the old ingredient.
        var notes = await NotesAsync(old, replacement, uses, cancellationToken);
        await new StepRewriter(database).RewriteAsync(recipes, id, ReplaceSwaps(old, replacement), cancellationToken);

        await database.Set<RecipeIngredient>().Where(line => line.IngredientId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(line => line.IngredientId, to), cancellationToken);
        await database.Set<VariationChange>().Where(change => change.IngredientId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(change => change.IngredientId, to), cancellationToken);
        await database.Set<ContributionChange>().Where(change => change.IngredientId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(change => change.IngredientId, to), cancellationToken);
        await database.Set<ContributionChange>().Where(change => change.WasIngredientId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(change => change.WasIngredientId, to), cancellationToken);
        await database.RemovedIngredients.Where(removed => removed.ReplacedById == id)
            .ExecuteUpdateAsync(set => set.SetProperty(removed => removed.ReplacedById, to), cancellationToken);

        await MoveFoodRulesAsync(id, to, cancellationToken);
        await MoveSwapsAsync(id, replacement, cancellationToken);
        await MoveAtHomeRowsAsync(id, to, cancellationToken);
        await RaiseStampsAsync(recipes, cancellationToken);
        database.IngredientReplacements.AddRange(notes);
        await database.SaveChangesAsync(cancellationToken);
    }

    // One note for each author whose recipe or variation of their own uses the ingredient, and one for each member whose
    // contributed variation does. A member who left gets none.
    private async Task<List<IngredientReplacement>> NotesAsync(
        Ingredient old, Ingredient replacement, IReadOnlyList<IngredientUse> uses, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var recipeIds = uses.Select(use => use.RecipeId).Distinct().ToArray();
        var recipes = await database.Recipes.AsNoTracking()
            .Where(recipe => recipeIds.Contains(recipe.Id))
            .Select(recipe => new { recipe.Id, recipe.AuthorId, recipe.Language, Left = recipe.Author.LeftAt != null })
            .ToDictionaryAsync(recipe => recipe.Id, cancellationToken);
        var contributionIds = uses.Where(use => use.ContributionId is not null).Select(use => use.ContributionId!.Value).Distinct().ToArray();
        var creators = await database.Contributions.AsNoTracking()
            .Where(contribution => contributionIds.Contains(contribution.Id))
            .Select(contribution => new { contribution.Id, contribution.CreatorId, Left = contribution.Creator.LeftAt != null })
            .ToDictionaryAsync(contribution => contribution.Id, cancellationToken);

        var notes = new List<IngredientReplacement>();
        foreach (var use in uses.Where(use => use.ContributionId is null))
        {
            var recipe = recipes[use.RecipeId];
            if (!recipe.Left)
            {
                notes.Add(Note(recipe.Id, recipe.AuthorId, null, recipe.Language));
            }
        }
        foreach (var use in uses.Where(use => use.ContributionId is not null))
        {
            var creator = creators[use.ContributionId!.Value];
            if (!creator.Left)
            {
                notes.Add(Note(use.RecipeId, creator.CreatorId, creator.Id, recipes[use.RecipeId].Language));
            }
        }

        return [.. notes.DistinctBy(note => (note.RecipeId, note.UserId, note.ContributionId))];

        IngredientReplacement Note(int recipeId, int userId, int? contributionId, string? language) => new()
        {
            RecipeId = recipeId,
            UserId = userId,
            ContributionId = contributionId,
            Was = RecipeMapping.NameIn(old, language),
            Now = RecipeMapping.NameIn(replacement, language),
            CreatedAt = now,
        };
    }

    // The words of the old ingredient and the words the replacement has in the same language, else in the other one.
    internal static IReadOnlyList<WordSwap> ReplaceSwaps(Ingredient old, Ingredient replacement)
    {
        var pairs = new (string? Was, string? Now, string Language)[]
        {
            (old.NameNl, replacement.NameNl ?? replacement.NameEn, RecipeLanguages.Dutch),
            (old.PluralNl, replacement.PluralNl ?? replacement.NameNl ?? replacement.PluralEn ?? replacement.NameEn, RecipeLanguages.Dutch),
            (old.NameEn, replacement.NameEn ?? replacement.NameNl, RecipeLanguages.English),
            (old.PluralEn, replacement.PluralEn ?? replacement.NameEn ?? replacement.PluralNl ?? replacement.NameNl, RecipeLanguages.English),
        };
        return [.. pairs.Where(pair => pair.Was is not null && pair.Now is not null).Select(pair => new WordSwap(pair.Was!, pair.Now!, pair.Language))];
    }

    // A member, a group or a meal that has a row for the replacement already keeps that row, and the old one goes.
    private async Task MoveFoodRulesAsync(int id, int to, CancellationToken cancellationToken)
    {
        var rules = await database.FoodRules.Where(rule => rule.IngredientId == id).ToListAsync(cancellationToken);
        var have = (await database.FoodRules.Where(rule => rule.IngredientId == to).Select(rule => rule.UserId).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var rule in rules)
        {
            if (have.Add(rule.UserId))
            {
                rule.IngredientId = to;
            }
            else
            {
                database.FoodRules.Remove(rule);
            }
        }

        var groupRules = await database.GroupFoodRules.Where(rule => rule.IngredientId == id).ToListAsync(cancellationToken);
        var haveGroups = (await database.GroupFoodRules.Where(rule => rule.IngredientId == to).Select(rule => rule.GroupId).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var rule in groupRules)
        {
            if (haveGroups.Add(rule.GroupId))
            {
                rule.IngredientId = to;
            }
            else
            {
                database.GroupFoodRules.Remove(rule);
            }
        }

        var ticks = await database.PlannedMealFrozen.Where(tick => tick.IngredientId == id).ToListAsync(cancellationToken);
        var haveMeals = (await database.PlannedMealFrozen.Where(tick => tick.IngredientId == to).Select(tick => tick.MealId).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var tick in ticks)
        {
            if (haveMeals.Add(tick.MealId))
            {
                tick.IngredientId = to;
            }
            else
            {
                database.PlannedMealFrozen.Remove(tick);
            }
        }

        var guests = await database.PlannedMealGuestIngredients.Where(guest => guest.IngredientId == id).ToListAsync(cancellationToken);
        var haveGuests = (await database.PlannedMealGuestIngredients.Where(guest => guest.IngredientId == to).Select(guest => guest.MealId).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var guest in guests)
        {
            if (haveGuests.Add(guest.MealId))
            {
                guest.IngredientId = to;
            }
            else
            {
                database.PlannedMealGuestIngredients.Remove(guest);
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    // The At home rows move to the replacement; two rows of one list that then hold the same pack and
    // freezer tick become one, their counts added up.
    private async Task MoveAtHomeRowsAsync(int id, int to, CancellationToken cancellationToken)
    {
        var moving = await database.AtHomeItems.Where(row => row.IngredientId == id).ToListAsync(cancellationToken);
        if (moving.Count == 0)
        {
            return;
        }

        var targets = await database.AtHomeItems.Where(row => row.IngredientId == to).ToListAsync(cancellationToken);
        foreach (var row in moving)
        {
            var twin = targets.FirstOrDefault(other => other.GroupId == row.GroupId && other.OwnerId == row.OwnerId
                && other.PackAmount == row.PackAmount && other.PackUnit == row.PackUnit && other.InFreezer == row.InFreezer);
            if (twin is null)
            {
                row.IngredientId = to;
                targets.Add(row);
            }
            else
            {
                twin.Count += row.Count;
                database.AtHomeItems.Remove(row);
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private const int AfterTheReplacementsOwn = 100_000;

    // A swap moves to the replacement, on the side the old ingredient was on. It goes instead when the replacement has the
    // pair already, when it would swap an ingredient for itself, or when the replacement is unchecked (a swap needs labels).
    private async Task MoveSwapsAsync(int id, Ingredient replacement, CancellationToken cancellationToken)
    {
        var to = replacement.Id;
        var moving = await database.IngredientSwaps.Where(swap => swap.FromIngredientId == id || swap.ToIngredientId == id).ToListAsync(cancellationToken);
        var pairs = (await database.IngredientSwaps.AsNoTracking()
            .Where(swap => swap.FromIngredientId != id && swap.ToIngredientId != id)
            .Select(swap => new { swap.FromIngredientId, swap.ToIngredientId })
            .ToListAsync(cancellationToken))
            .Select(swap => (swap.FromIngredientId, swap.ToIngredientId)).ToHashSet();

        var affected = new HashSet<int>();
        foreach (var swap in moving)
        {
            affected.Add(swap.FromIngredientId);
            var pair = (From: swap.FromIngredientId == id ? to : swap.FromIngredientId, To: swap.ToIngredientId == id ? to : swap.ToIngredientId);
            if (!replacement.LabelsVerified || pair.From == pair.To || !pairs.Add(pair))
            {
                database.IngredientSwaps.Remove(swap);
                continue;
            }

            if (swap.FromIngredientId == id)
            {
                // Behind the swaps the replacement has already: the renumbering below keeps this order.
                swap.Position += AfterTheReplacementsOwn;
            }

            (swap.FromIngredientId, swap.ToIngredientId) = pair;
            affected.Add(pair.From);
        }

        await database.SaveChangesAsync(cancellationToken);

        // Each ingredient whose swaps changed counts from 0 again, in the order they had.
        foreach (var from in affected)
        {
            var ordered = await database.IngredientSwaps.Where(swap => swap.FromIngredientId == from).OrderBy(swap => swap.Position).ThenBy(swap => swap.Id).ToListAsync(cancellationToken);
            for (var index = 0; index < ordered.Count; index++)
            {
                ordered[index].Position = index;
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
