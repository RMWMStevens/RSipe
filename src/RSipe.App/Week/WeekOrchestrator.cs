using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.App.Recipes;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Week;

/// <summary>
/// The week plan actions behind the API. A group's plan is open to the members who accepted the group, and an "Only me"
/// plan to its owner alone: anyone else, an invited person included, gets <see cref="WeekOutcome.NotFound"/>. Any accepted
/// member may edit or delete any meal of the group. A recipe can be planned when it is published.
/// See docs/features/week-plan.md.
/// </summary>
public sealed class WeekOrchestrator(RSipeDbContext database, TimeProvider clock, ILogger<WeekOrchestrator> logger)
{
    /// <summary>
    /// The meals of one plan that cover a day from <paramref name="from"/> to <paramref name="to"/>, oldest first, or
    /// <see langword="null"/> when <paramref name="groupId"/> is a group the caller is not in. <see cref="WeekMeal.MarkedCooked"/>
    /// tells whether someone of the plan has the recipe marked as cooked on its cooking day.
    /// </summary>
    public async Task<WeekMeal[]?> ListAsync(int me, int? groupId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (groupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
        {
            return null;
        }

        // A meal that started up to DaysMax - 1 days before the range can still cover its first day.
        var earliest = from.AddDays(1 - WeekRules.DaysMax);
        var plan = PlanOf(me, groupId).AsNoTracking()
            .Where(meal => meal.Day >= earliest && meal.Day <= to);
        var meals = await plan.Include(meal => meal.Frozen).Include(meal => meal.GuestIngredients).AsSplitQuery()
            .OrderBy(meal => meal.Day).ThenBy(meal => meal.Id).ToArrayAsync(cancellationToken);
        WeekMeal[] listed = [.. meals.Select(ToMeal).Where(meal => meal.LastDay >= from)];
        return await WithCookedAsync(me, groupId, await WithGuestNamesAsync(me, listed, cancellationToken), cancellationToken);
    }

    /// <summary>One meal of a plan the caller may see, or <see langword="null"/>: the recipe opened from a meal reads its guest rules here.</summary>
    public async Task<WeekMeal?> GetAsync(int id, int me, CancellationToken cancellationToken) =>
        await FindAsync(id, me, cancellationToken) is { } meal ? await NamedAsync(me, meal, cancellationToken) : null;

    private async Task<WeekMeal> NamedAsync(int me, PlannedMeal meal, CancellationToken cancellationToken) =>
        (await WithGuestNamesAsync(me, [ToMeal(meal)], cancellationToken))[0];

    // The stored guest ingredients the caller may not see. Their form lacks them, so their save keeps them.
    private async Task<int[]> HiddenGuestsAsync(int me, IEnumerable<PlannedMealGuestIngredient> stored, CancellationToken cancellationToken)
    {
        int[] ids = [.. stored.Select(row => row.IngredientId)];
        return ids.Length == 0
            ? ids
            : [.. ids.Except(await RecipeOrchestrator.VisibleIngredients(database, me).Where(ingredient => ids.Contains(ingredient.Id)).Select(ingredient => ingredient.Id).ToArrayAsync(cancellationToken))];
    }

    // Names the ingredients the guests leave out. One the caller may not see is left out: no recipe they can open has it.
    private async Task<WeekMeal[]> WithGuestNamesAsync(int me, WeekMeal[] meals, CancellationToken cancellationToken)
    {
        int[] ids = [.. meals.SelectMany(meal => meal.Guests?.Without ?? []).Select(ingredient => ingredient.Id).Distinct()];
        if (ids.Length == 0)
            return meals;

        var names = (await RecipeOrchestrator.VisibleIngredients(database, me).AsNoTracking().Where(ingredient => ids.Contains(ingredient.Id)).ToListAsync(cancellationToken))
            .ToDictionary(ingredient => ingredient.Id, RecipeMapping.NameOf);
        return [.. meals.Select(meal =>
        {
            if (meal.Guests is not { } guests)
                return meal;
            var named = guests with { Without = [.. guests.Without.Where(ingredient => names.ContainsKey(ingredient.Id)).Select(ingredient => names[ingredient.Id])] };
            return meal with { Guests = named.IsEmpty ? null : named };
        })];
    }

    // True when every ingredient of the guest rules is one the caller may see in the catalogue, or one the meal has already.
    private async Task<bool> KnowsGuestsAsync(int me, GuestRules? guests, IEnumerable<PlannedMealGuestIngredient> stored, CancellationToken cancellationToken)
    {
        int[] ids = [.. (guests?.Without ?? []).Select(ingredient => ingredient.Id).Except(stored.Select(row => row.IngredientId))];
        return ids.Length == 0
            || await RecipeOrchestrator.VisibleIngredients(database, me).CountAsync(ingredient => ids.Contains(ingredient.Id), cancellationToken) == ids.Length;
    }

    // The tick: a meal shows "Cooked" when someone of the plan has its recipe marked as cooked on its cooking day,
    // wherever it was marked. The plan's people are the group's accepted members, or the caller for an own plan.
    // Rows outside the 12 months of ViewRetention count for nothing, also before the sweep ran.
    private async Task<WeekMeal[]> WithCookedAsync(int me, int? groupId, WeekMeal[] meals, CancellationToken cancellationToken)
    {
        if (meals.Length == 0)
            return meals;
        int[] audience = groupId is { } group ? [me, .. await CookedAudience.AcceptedMembersAsync(database, group, me, cancellationToken)] : [me];
        var cutoff = ViewRetention.Cutoff(clock);
        var recipeIds = meals.Select(meal => meal.RecipeId).Distinct().ToArray();
        var days = meals.Select(meal => meal.Day).Distinct().ToArray();
        var cooked = (await database.CookedMeals.AsNoTracking()
                .Where(row => recipeIds.Contains(row.RecipeId) && days.Contains(row.Day) && row.Day >= cutoff && audience.Contains(row.UserId))
                .Select(row => new { row.RecipeId, row.Day })
                .ToListAsync(cancellationToken))
            .Select(row => (row.RecipeId, row.Day))
            .ToHashSet();
        return [.. meals.Select(meal => cooked.Contains((meal.RecipeId, meal.Day)) ? meal with { MarkedCooked = true } : meal)];
    }

    /// <summary>
    /// The shopping days of a group's plan, or of the caller's own with no group, or <see langword="null"/> when
    /// <paramref name="groupId"/> is a group the caller is not in.
    /// </summary>
    public async Task<WeekShoppingDays?> ShoppingDaysAsync(int me, int? groupId, CancellationToken cancellationToken)
    {
        if (groupId is not { } group)
        {
            var own = await database.Users.Where(user => user.Id == me).Select(user => user.ShoppingDays).SingleAsync(cancellationToken);
            return new WeekShoppingDays(null, own);
        }

        if (!await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
        {
            return null;
        }

        var days = await database.Groups.Where(row => row.Id == group).Select(row => row.ShoppingDays).SingleAsync(cancellationToken);
        return new WeekShoppingDays(group, days);
    }

    /// <summary>
    /// Sets the shopping days of a plan: any accepted member sets a group's. The last save wins. Returns
    /// <see cref="WeekOutcome.NotFound"/> for a group the caller is not in.
    /// </summary>
    public async Task<WeekOutcome> SetShoppingDaysAsync(int me, WeekShoppingDays request, CancellationToken cancellationToken)
    {
        if (request.GroupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
        {
            return WeekOutcome.NotFound;
        }

        if ((request.Days & ~WeekTrips.All) != 0)
        {
            return WeekOutcome.Invalid;
        }

        if (request.GroupId is { } id)
        {
            await database.Groups.Where(row => row.Id == id)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.ShoppingDays, request.Days), cancellationToken);
        }
        else
        {
            await database.Users.Where(user => user.Id == me)
                .ExecuteUpdateAsync(set => set.SetProperty(user => user.ShoppingDays, request.Days), cancellationToken);
        }

        logger.LogInformation("Shopping days of group {GroupId} set by user {UserId}", request.GroupId, me);
        return WeekOutcome.Ok;
    }

    /// <summary>
    /// Puts a meal in the group's plan, or in the caller's own with no group. The recipe must be published; a ticked
    /// ingredient that the recipe has no line for is left out. A plan that has the recipe on that start day already
    /// gets no second meal: the result is <see cref="WeekOutcome.Planned"/> with the meal that is there.
    /// </summary>
    public async Task<WeekResult> CreateAsync(int me, WeekMealRequest request, CancellationToken cancellationToken)
    {
        if (request.GroupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
        {
            return WeekResult.NotFound;
        }

        if (WeekRules.Problem(request, Today()) is { } problem)
        {
            return WeekResult.Invalid(problem);
        }

        var lines = await PublishedLinesAsync(request.RecipeId, cancellationToken);
        if (lines is null)
        {
            return WeekResult.Invalid("recipe");
        }

        if (!await KnowsGuestsAsync(me, request.Guests, [], cancellationToken))
        {
            return WeekResult.Invalid("guests");
        }

        // The same recipe on the same start day of the same plan is added once: a second add answers with the meal that is there.
        var planned = await PlanOf(me, request.GroupId).AsNoTracking().Include(meal => meal.Frozen).Include(meal => meal.GuestIngredients).AsSplitQuery()
            .OrderBy(meal => meal.Id)
            .FirstOrDefaultAsync(meal => meal.RecipeId == request.RecipeId && meal.Day == request.Day, cancellationToken);
        if (planned is not null)
        {
            return new WeekResult(WeekOutcome.Planned, await NamedAsync(me, planned, cancellationToken));
        }

        // Every meal of the plan counts, whatever its day, so an edit of a day can never make room.
        var counted = await PlanOf(me, request.GroupId).CountAsync(cancellationToken);
        if (counted >= WeekRules.PlanMax)
        {
            return WeekResult.Full;
        }

        var meal = new PlannedMeal
        {
            GroupId = request.GroupId,
            OwnerId = request.GroupId is null ? me : null,
            RecipeId = request.RecipeId,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        Apply(meal, request, lines);
        database.PlannedMeals.Add(meal);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Week meal {MealId} created by user {UserId}", meal.Id, me);
        return new WeekResult(WeekOutcome.Created, await NamedAsync(me, meal, cancellationToken));
    }

    /// <summary>
    /// Edits a meal's day, days, people, servings and ticked ingredients. The plan and the recipe stay. A recipe that is a
    /// draft again does not stop the edit, so the meal can still be moved or deleted.
    /// </summary>
    public async Task<WeekResult> UpdateAsync(int id, int me, WeekMealRequest request, CancellationToken cancellationToken)
    {
        var meal = await FindAsync(id, me, cancellationToken);
        if (meal is null)
        {
            return WeekResult.NotFound;
        }

        if (WeekRules.Problem(request, Today()) is { } problem)
        {
            return WeekResult.Invalid(problem);
        }

        if (!await KnowsGuestsAsync(me, request.Guests, meal.GuestIngredients, cancellationToken))
        {
            return WeekResult.Invalid("guests");
        }

        var hidden = await HiddenGuestsAsync(me, meal.GuestIngredients, cancellationToken);
        Apply(meal, request, await LinesOfAsync(meal.RecipeId, cancellationToken), hidden);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Week meal {MealId} edited by user {UserId}", id, me);
        return new WeekResult(WeekOutcome.Ok, await NamedAsync(me, meal, cancellationToken));
    }

    public async Task<WeekOutcome> DeleteAsync(int id, int me, CancellationToken cancellationToken)
    {
        var meal = await FindAsync(id, me, cancellationToken);
        if (meal is null)
        {
            return WeekOutcome.NotFound;
        }

        database.PlannedMeals.Remove(meal);
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Week meal {MealId} deleted by user {UserId}", id, me);
        return WeekOutcome.Ok;
    }

    /// <summary>Deletes a member's own plan, for a member who leaves the app: their row stays, so the database's cascade does not do it.</summary>
    internal static Task<int> DeleteOwnPlanAsync(RSipeDbContext database, int userId, CancellationToken cancellationToken) =>
        database.PlannedMeals.Where(meal => meal.OwnerId == userId).ExecuteDeleteAsync(cancellationToken);

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    /// <summary>The meals a member may see and change: those of the groups they accepted, and of their own plan.</summary>
    internal static IQueryable<PlannedMeal> MealsOf(RSipeDbContext database, int me) =>
        database.PlannedMeals.Where(meal => meal.OwnerId == me
            || database.GroupMembers.Any(row => row.GroupId == meal.GroupId && row.UserId == me && row.AcceptedAt != null));

    // The meals of one plan: a group's, or the member's own with a null group.
    private IQueryable<PlannedMeal> PlanOf(int me, int? groupId) =>
        database.PlannedMeals.Where(meal => groupId == null ? meal.OwnerId == me : meal.GroupId == groupId);

    private Task<PlannedMeal?> FindAsync(int id, int me, CancellationToken cancellationToken) =>
        MealsOf(database, me).Include(meal => meal.Frozen).Include(meal => meal.GuestIngredients).AsSplitQuery()
            .FirstOrDefaultAsync(meal => meal.Id == id, cancellationToken);

    // The catalogue ids of the lines of a published recipe, or null when there is no such recipe.
    private async Task<int[]?> PublishedLinesAsync(int recipeId, CancellationToken cancellationToken)
    {
        var published = await database.Recipes.AsNoTracking()
            .AnyAsync(recipe => recipe.Id == recipeId && recipe.PublishedAt != null, cancellationToken);
        return published ? await LinesOfAsync(recipeId, cancellationToken) : null;
    }

    private Task<int[]> LinesOfAsync(int recipeId, CancellationToken cancellationToken) =>
        database.Recipes.Where(recipe => recipe.Id == recipeId).SelectMany(recipe => recipe.Ingredients).Select(line => line.IngredientId)
            .ToArrayAsync(cancellationToken);

    // Sets the fields an edit may touch, and keeps as ticked ingredients only those the recipe has a line for.
    private static void Apply(PlannedMeal meal, WeekMealRequest request, int[] recipeIngredientIds, int[]? hidden = null)
    {
        meal.Day = request.Day;
        meal.Days = request.Days;
        meal.People = request.People;
        meal.Servings = request.Servings;
        var ticked = request.FrozenIngredientIds.Intersect(recipeIngredientIds).ToHashSet();
        meal.Frozen.RemoveAll(row => !ticked.Contains(row.IngredientId));
        foreach (var ingredientId in ticked.Except(meal.Frozen.Select(row => row.IngredientId)).ToList())
        {
            meal.Frozen.Add(new PlannedMealFrozen { IngredientId = ingredientId });
        }

        if (request.Guests is not { } guests)
        {
            return;
        }

        meal.GuestDiet = guests.Diet;
        meal.GuestAllergens = guests.Allergens == Allergens.None ? null : guests.Allergens;
        var without = guests.Without.Select(ingredient => ingredient.Id).ToHashSet();
        meal.GuestIngredients.RemoveAll(row => !without.Contains(row.IngredientId) && hidden?.Contains(row.IngredientId) != true);
        foreach (var ingredientId in without.Except(meal.GuestIngredients.Select(row => row.IngredientId)).ToList())
        {
            meal.GuestIngredients.Add(new PlannedMealGuestIngredient { IngredientId = ingredientId });
        }
    }

    // The meal with its guest rules, whose ingredients are ids here: WithGuestNamesAsync names them.
    internal static WeekMeal ToMeal(PlannedMeal meal)
    {
        var guests = new GuestRules(meal.GuestDiet, meal.GuestAllergens ?? Allergens.None,
            [.. meal.GuestIngredients.Select(row => row.IngredientId).Order().Select(id => new IngredientName(id, null, null, null, null))]);
        return new WeekMeal(meal.Id, meal.GroupId, meal.RecipeId, meal.Day, meal.Days, meal.People, meal.Servings,
            [.. meal.Frozen.Select(row => row.IngredientId).Order()], Guests: guests.IsEmpty ? null : guests);
    }
}
