using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.DAL;
using RSipe.DAL.Entities;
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
    /// <see langword="null"/> when <paramref name="groupId"/> is a group the caller is not in.
    /// </summary>
    public async Task<WeekMeal[]?> ListAsync(int me, int? groupId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (groupId is { } group && !await GroupOrchestrator.IsMemberAsync(database, group, me, cancellationToken))
        {
            return null;
        }

        // A meal that started up to DaysMax - 1 days before the range can still cover its first day.
        var earliest = from.AddDays(1 - WeekRules.DaysMax);
        var plan = database.PlannedMeals.AsNoTracking()
            .Where(meal => groupId == null ? meal.OwnerId == me : meal.GroupId == groupId)
            .Where(meal => meal.Day >= earliest && meal.Day <= to);
        var meals = await plan.Include(meal => meal.Frozen).OrderBy(meal => meal.Day).ThenBy(meal => meal.Id).ToArrayAsync(cancellationToken);
        return [.. meals.Select(ToMeal).Where(meal => meal.LastDay >= from)];
    }

    /// <summary>
    /// Puts a meal in the group's plan, or in the caller's own with no group. The recipe must be published; a ticked
    /// ingredient that the recipe has no line for is left out.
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

        // A meal that started more than DaysMax - 1 days ago is over, so it does not count, unless the new meal is
        // dated that far back too: then every meal of the plan counts, so past dates are no way around the cap.
        var firstOpenDay = Today().AddDays(1 - WeekRules.DaysMax);
        var countFrom = request.Day < firstOpenDay ? DateOnly.MinValue : firstOpenDay;
        var counted = await database.PlannedMeals.CountAsync(
            meal => meal.Day >= countFrom && (request.GroupId == null ? meal.OwnerId == me : meal.GroupId == request.GroupId), cancellationToken);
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
        return new WeekResult(WeekOutcome.Created, ToMeal(meal));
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

        Apply(meal, request, await LinesOfAsync(meal.RecipeId, cancellationToken));
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Week meal {MealId} edited by user {UserId}", id, me);
        return new WeekResult(WeekOutcome.Ok, ToMeal(meal));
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

    // A meal of a group the caller accepted, or of the caller's own plan.
    private Task<PlannedMeal?> FindAsync(int id, int me, CancellationToken cancellationToken) =>
        database.PlannedMeals.Include(meal => meal.Frozen)
            .Where(meal => meal.Id == id && (meal.OwnerId == me
                || database.GroupMembers.Any(row => row.GroupId == meal.GroupId && row.UserId == me && row.AcceptedAt != null)))
            .FirstOrDefaultAsync(cancellationToken);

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
    private static void Apply(PlannedMeal meal, WeekMealRequest request, int[] recipeIngredientIds)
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
    }

    private static WeekMeal ToMeal(PlannedMeal meal) =>
        new(meal.Id, meal.GroupId, meal.RecipeId, meal.Day, meal.Days, meal.People, meal.Servings, [.. meal.Frozen.Select(row => row.IngredientId).Order()]);
}
