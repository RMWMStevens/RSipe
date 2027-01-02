using Microsoft.EntityFrameworkCore;
using RSipe.App.Recipes;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Ingredients;

// Removing an ingredient: everything that points at it moves to the replacement in one transaction.
public sealed partial class IngredientAdminOrchestrator
{
    /// <summary>
    /// Removes an ingredient. Nothing may use it, or <paramref name="replaceWith"/> names the ingredients that take its place:
    /// every line, change, food rule and tick moves to them, its words in the steps become theirs, and each author gets a note.
    /// A rule or tick that a replacement has already is not made twice. With one replacement its swaps move to it too, and a
    /// name or id typed later finds it. With several, each line becomes one line per part, the recipe gets a new version, and
    /// the swaps go. The names stay as a record of the removal (<see cref="RemovedIngredient"/>).
    /// Returns <see cref="IngredientAdminResult.Missing"/> when the ingredient is not there, or the rules the call breaks.
    /// </summary>
    public async Task<IngredientAdminResult> RemoveAsync(int id, IReadOnlyList<int> replaceWith, CancellationToken cancellationToken)
    {
        var old = await database.Ingredients.AsNoTracking().FirstOrDefaultAsync(ingredient => ingredient.Id == id, cancellationToken);
        if (old is null)
            return IngredientAdminResult.Missing;

        var wanted = replaceWith.Distinct().ToArray();
        var found = await database.Ingredients.AsNoTracking()
            .Where(ingredient => wanted.Contains(ingredient.Id) && ingredient.Id != id)
            .ToDictionaryAsync(ingredient => ingredient.Id, cancellationToken);
        if (found.Count != wanted.Length)
            return IngredientAdminResult.Rejected("replaceWith", RecipeRule.UnknownValue);

        List<Ingredient> parts = [.. wanted.Select(part => found[part])];
        var uses = await IngredientUses.FindAsync(database, id, null, cancellationToken);
        if (parts.Count == 0 && await NeedsReplacementAsync(id, uses.Count, cancellationToken))
            return IngredientAdminResult.Rejected("replaceWith", RecipeRule.Required);

        // Leaving without a commit undoes the moves.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        if (parts.Count > 0 && !await MoveToAsync(old, parts, uses, cancellationToken))
            return IngredientAdminResult.Rejected("replaceWith", RecipeRule.NeedsIngredientsInSteps);

        database.RemovedIngredients.Add(new RemovedIngredient
        {
            OldId = id,
            NameNlNormalized = old.NameNlNormalized,
            NameEnNormalized = old.NameEnNormalized,
            // One id can't stand for several parts.
            ReplacedById = parts.Count == 1 ? parts[0].Id : null,
            RemovedAt = clock.GetUtcNow().UtcDateTime,
        });
        await database.SaveChangesAsync(cancellationToken);
        await database.Ingredients.Where(ingredient => ingredient.Id == id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return IngredientAdminResult.Done();
    }

    // False when several replacements would leave a published recipe with an ingredient that no step names.
    private async Task<bool> MoveToAsync(Ingredient old, IReadOnlyList<Ingredient> parts, IReadOnlyList<IngredientUse> uses, CancellationToken cancellationToken)
    {
        var id = old.Id;
        int[] to = [.. parts.Select(part => part.Id)];
        var single = to.Length == 1 ? parts[0] : null;
        var recipes = uses.Select(use => use.RecipeId).Distinct().ToArray();

        // The notes first: they read the recipes and variations by the old ingredient.
        var notes = await NotesAsync(old, parts, uses, cancellationToken);
        var covered = single is null ? await CoveredAsync(recipes, cancellationToken) : [];
        await new StepRewriter(database).RewriteAsync(recipes, id, ReplaceSwaps(old, single ?? Joined(parts)), cancellationToken);

        if (single is null)
        {
            await SplitLinesAsync(old, to, recipes, cancellationToken);
        }
        else
        {
            var part = single.Id;
            await database.Set<RecipeIngredient>().Where(line => line.IngredientId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(line => line.IngredientId, part), cancellationToken);
            await database.Set<VariationChange>().Where(change => change.IngredientId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(change => change.IngredientId, part), cancellationToken);
            await database.Set<ContributionChange>().Where(change => change.IngredientId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(change => change.IngredientId, part), cancellationToken);
            await database.Set<ContributionChange>().Where(change => change.WasIngredientId == id)
                .ExecuteUpdateAsync(set => set.SetProperty(change => change.WasIngredientId, part), cancellationToken);
        }

        int? successor = single?.Id;
        await database.RemovedIngredients.Where(removed => removed.ReplacedById == id)
            .ExecuteUpdateAsync(set => set.SetProperty(removed => removed.ReplacedById, successor), cancellationToken);

        await MoveFoodRulesAsync(id, to, cancellationToken);
        await MoveSwapsAsync(id, single, cancellationToken);
        await MoveAtHomeRowsAsync(id, to, cancellationToken);
        await RaiseStampsAsync(recipes, cancellationToken);
        database.IngredientReplacements.AddRange(notes);
        await database.SaveChangesAsync(cancellationToken);
        return single is not null || await StillCoveredAsync(covered, recipes, cancellationToken);
    }

    // One note for each author whose recipe or variation of their own uses the ingredient, and one for each member whose
    // contributed variation does. A member who left gets none.
    private async Task<List<IngredientReplacement>> NotesAsync(
        Ingredient old, IReadOnlyList<Ingredient> parts, IReadOnlyList<IngredientUse> uses, CancellationToken cancellationToken)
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
            Now = Join(parts.Select(part => RecipeMapping.NameIn(part, language)), language),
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

    // Each member, group or meal with a row for the old ingredient gets one for each part. A part it has a row for already is skipped.
    private async Task MoveFoodRulesAsync(int id, int[] to, CancellationToken cancellationToken)
    {
        var rules = await database.FoodRules.Where(rule => rule.IngredientId == id).ToListAsync(cancellationToken);
        var have = (await database.FoodRules.Where(rule => rule.IngredientId != null && to.Contains(rule.IngredientId.Value))
            .Select(rule => new { rule.UserId, rule.IngredientId }).ToListAsync(cancellationToken))
            .Select(rule => (rule.UserId, rule.IngredientId!.Value)).ToHashSet();
        foreach (var rule in rules)
        {
            Move(rule, to.Where(part => have.Add((rule.UserId, part))).ToList(), (row, part) => row.IngredientId = part);
        }

        var groupRules = await database.GroupFoodRules.Where(rule => rule.IngredientId == id).ToListAsync(cancellationToken);
        var haveGroups = (await database.GroupFoodRules.Where(rule => rule.IngredientId != null && to.Contains(rule.IngredientId.Value))
            .Select(rule => new { rule.GroupId, rule.IngredientId }).ToListAsync(cancellationToken))
            .Select(rule => (rule.GroupId, rule.IngredientId!.Value)).ToHashSet();
        foreach (var rule in groupRules)
        {
            Move(rule, to.Where(part => haveGroups.Add((rule.GroupId, part))).ToList(), (row, part) => row.IngredientId = part);
        }

        var ticks = await database.PlannedMealFrozen.Where(tick => tick.IngredientId == id).ToListAsync(cancellationToken);
        var haveMeals = (await database.PlannedMealFrozen.Where(tick => to.Contains(tick.IngredientId))
            .Select(tick => new { tick.MealId, tick.IngredientId }).ToListAsync(cancellationToken))
            .Select(tick => (tick.MealId, tick.IngredientId)).ToHashSet();
        foreach (var tick in ticks)
        {
            Move(tick, to.Where(part => haveMeals.Add((tick.MealId, part))).ToList(), (row, part) => row.IngredientId = part);
        }

        var guests = await database.PlannedMealGuestIngredients.Where(guest => guest.IngredientId == id).ToListAsync(cancellationToken);
        var haveGuests = (await database.PlannedMealGuestIngredients.Where(guest => to.Contains(guest.IngredientId))
            .Select(guest => new { guest.MealId, guest.IngredientId }).ToListAsync(cancellationToken))
            .Select(guest => (guest.MealId, guest.IngredientId)).ToHashSet();
        foreach (var guest in guests)
        {
            Move(guest, to.Where(part => haveGuests.Add((guest.MealId, part))).ToList(), (row, part) => row.IngredientId = part);
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    // The tracked row goes to the first of the parts, and a copy of it to each other one. With no part it goes.
    private void Move<T>(T row, List<int> parts, Action<T, int> setIngredient)
        where T : class
    {
        if (parts.Count == 0)
        {
            database.Remove(row);
            return;
        }

        foreach (var part in parts.Skip(1))
        {
            Copy(row, copy => setIngredient(copy, part));
        }

        setIngredient(row, parts[0]);
    }

    // Adds a row with the values of this one and a new id.
    private T Copy<T>(T row, Action<T> change)
        where T : class
    {
        var copy = (T)database.Entry(row).CurrentValues.ToObject();
        var entry = database.Entry(copy);
        entry.Property("Id").CurrentValue = 0;
        change(copy);
        database.Add(copy);
        return copy;
    }

    // The At home rows move to each part; two rows of one list that then hold the same ingredient, pack and
    // freezer tick become one, their counts added up.
    private async Task MoveAtHomeRowsAsync(int id, int[] to, CancellationToken cancellationToken)
    {
        var moving = await database.AtHomeItems.Where(row => row.IngredientId == id).ToListAsync(cancellationToken);
        if (moving.Count == 0)
        {
            return;
        }

        var targets = await database.AtHomeItems.Where(row => row.IngredientId != null && to.Contains(row.IngredientId.Value)).ToListAsync(cancellationToken);
        foreach (var row in moving)
        {
            var count = row.Count;
            var used = false;
            foreach (var part in to)
            {
                var twin = targets.FirstOrDefault(other => other.IngredientId == part && other.GroupId == row.GroupId && other.OwnerId == row.OwnerId
                    && other.PackAmount == row.PackAmount && other.PackUnit == row.PackUnit && other.InFreezer == row.InFreezer);
                if (twin is not null)
                {
                    twin.Count += count;
                }
                else if (!used)
                {
                    row.IngredientId = part;
                    targets.Add(row);
                    used = true;
                }
                else
                {
                    targets.Add(Copy(row, copy => (copy.IngredientId, copy.Count) = (part, count)));
                }
            }

            if (!used)
            {
                database.AtHomeItems.Remove(row);
            }
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private const int AfterTheReplacementsOwn = 100_000;

    // A swap moves to the replacement, on the side the old ingredient was on. It goes instead when there are several
    // replacements, when the replacement has the pair already, when it would swap an ingredient for itself, or when the
    // replacement is unchecked (a swap needs labels).
    private async Task MoveSwapsAsync(int id, Ingredient? replacement, CancellationToken cancellationToken)
    {
        var to = replacement?.Id ?? 0;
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
            if (replacement is not { LabelsVerified: true } || pair.From == pair.To || !pairs.Add(pair))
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
