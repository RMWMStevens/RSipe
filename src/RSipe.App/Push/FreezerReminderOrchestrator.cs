using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.App.Recipes;
using RSipe.App.Week;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Push;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Push;

/// <summary>
/// Sends the freezer reminders that are due. A device is due once per Amsterdam day, at or after its time. It gets a push
/// when the member's plans (their groups' and "Only me") have something to move for tomorrow. See
/// docs/features/freezer-reminders.md.
/// </summary>
public sealed class FreezerReminderOrchestrator(
    RSipeDbContext database,
    PushOrchestrator push,
    RecipeOrchestrator recipes,
    IPushSender sender,
    TimeProvider clock,
    ILogger<FreezerReminderOrchestrator> logger)
{
    /// <summary>How long a push service keeps a reminder for a device that is away.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromHours(4);

    /// <summary>
    /// Checks every due device. A push that fails is tried again at the next run, until midnight; one device's failure
    /// does not stop the others.
    /// </summary>
    public async Task SendDueAsync(TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var today = DateOnly.FromDateTime(local.DateTime);
        var minutes = (int)local.TimeOfDay.TotalMinutes;
        var sessionsSince = now.UtcDateTime - Sessions.Lifetime;

        // A session that ended of age, or a member who left, gets nothing, also before its row is deleted.
        var due = await database.PushSubscriptions
            .Where(row => row.Minutes <= minutes && (row.LastSentOn == null || row.LastSentOn < today))
            .Join(database.Sessions.Where(session => session.LastUsedAt > sessionsSince), row => row.SessionId, session => session.Id, (row, session) => new { Row = row, session.UserId })
            .Join(database.Users.Where(user => user.LeftAt == null), pair => pair.UserId, user => user.Id, (pair, _) => pair)
            .ToListAsync(cancellationToken);
        if (due.Count == 0)
        {
            return;
        }

        var keys = await push.KeysAsync(cancellationToken);
        foreach (var device in due)
        {
            // KeysAsync may clear the change tracker, so the row is attached again for its change.
            database.Attach(device.Row);
            try
            {
                await SendAsync(device.Row, device.UserId, keys, today, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Freezer reminder {SubscriptionId} failed", device.Row.Id);
            }

            database.ChangeTracker.Clear();
        }
    }

    private async Task SendAsync(PushSubscription row, int userId, VapidKeys keys, DateOnly today, CancellationToken cancellationToken)
    {
        var plans = await PlansAsync(userId, today.AddDays(1), row.Language, cancellationToken);
        if (plans.Count > 0)
        {
            var message = new PushMessage(ReminderText.Title(row.Language), ReminderText.Body(row.Language, plans));
            var payload = JsonSerializer.SerializeToUtf8Bytes(message, PushMessageJsonContext.Default.PushMessage);
            var outcome = await sender.SendAsync(new PushTarget(row.Endpoint, row.P256dh, row.Auth), keys, payload, TimeToLive, cancellationToken);
            if (outcome == PushOutcome.Failed)
            {
                return;
            }

            if (outcome == PushOutcome.Gone)
            {
                await database.PushSubscriptions.Where(other => other.Id == row.Id).ExecuteDeleteAsync(cancellationToken);
                logger.LogInformation("Freezer reminder {SubscriptionId} deleted: the push service no longer knows it", row.Id);
                return;
            }

            logger.LogInformation("Freezer reminder {SubscriptionId} sent", row.Id);
        }

        await database.PushSubscriptions.Where(other => other.Id == row.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(other => other.LastSentOn, today), cancellationToken);
    }

    // The plans with something to move for the day: the member's groups by name, then "Only me".
    private async Task<IReadOnlyList<PlanThaw>> PlansAsync(int userId, DateOnly day, string language, CancellationToken cancellationToken)
    {
        var earliest = day.AddDays(1 - WeekRules.DaysMax);
        var rows = await database.PlannedMeals.AsNoTracking()
            .Include(meal => meal.Frozen)
            .Where(meal => meal.Day >= earliest && meal.Day <= day)
            .Where(meal => meal.OwnerId == userId
                || database.GroupMembers.Any(member => member.GroupId == meal.GroupId && member.UserId == userId && member.AcceptedAt != null))
            .ToListAsync(cancellationToken);

        // Only the meals with something to move need their recipe read.
        var meals = rows.Select(WeekOrchestrator.ToMeal)
            .Where(meal => WeekFreeze.IsFromFreezer(meal, day) || (meal.Day == day && meal.FrozenIngredientIds.Length > 0))
            .ToList();
        if (meals.Count == 0)
        {
            return [];
        }

        var shown = new Dictionary<int, WeekRecipe>();
        foreach (var recipeId in meals.Select(meal => meal.RecipeId).Distinct())
        {
            if (await RecipeAsync(recipeId, userId, language, cancellationToken) is { } recipe)
            {
                shown[recipeId] = recipe;
            }
        }

        var groupIds = meals.Where(meal => meal.GroupId != null).Select(meal => meal.GroupId!.Value).Distinct().ToArray();
        var names = await database.Groups.Where(group => groupIds.Contains(group.Id))
            .ToDictionaryAsync(group => group.Id, group => group.Name, cancellationToken);

        return
        [
            .. meals.GroupBy(meal => meal.GroupId)
                .Select(plan => new PlanThaw(plan.Key is { } group ? names[group] : null, WeekThaw.ForDay(plan, shown, day)))
                .Where(plan => plan.Items.Count > 0)
                .OrderBy(plan => plan.Name is null)
                .ThenBy(plan => plan.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    // The recipe as the week page reads it in this language, or null when the member can't use it (a draft again, or gone).
    private async Task<WeekRecipe?> RecipeAsync(int recipeId, int userId, string language, CancellationToken cancellationToken)
    {
        var result = await recipes.GetAsync(recipeId, userId, admin: false, cancellationToken);
        if (result.Recipe is not { IsDraft: false } details)
        {
            return null;
        }

        var view = details.In(language);
        var names = view.Ingredients
            .DistinctBy(line => line.Ingredient.Id)
            .ToDictionary(line => line.Ingredient.Id, line => IngredientText.Name(line.Ingredient, null, Unit.None, language));
        return new WeekRecipe(recipeId, view.Name, true, view.YieldUnit, names);
    }
}
