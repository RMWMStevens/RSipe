using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Push;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib.Push;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.PushKit;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

// The job that sends the freezer reminders. The test clock stands at 8 December 2026, 10:00 in Amsterdam (09:00 UTC).
// See docs/features/freezer-reminders.md.
public sealed class FreezerReminderTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Name = "Chicken satay with rice";

    private static readonly DateOnly Tomorrow = Today.AddDays(1);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _client = null!;
    private RecipeDetails _satay = null!;
    private int _mia;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _mia = await _app.AddMemberAsync("Mia", Mia);
        _client = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _satay = await PublishedRecipeAsync(_client);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private int Ingredient(int line) => _satay.Ingredients[line].Ingredient.Id;

    private Task AddMealAsync(DateOnly day, int days = 1, int? group = null, int? frozenIngredient = null) =>
        _app.WithDatabaseAsync(async database =>
        {
            int? owner = group is null ? _mia : null;
            var meal = new PlannedMeal { GroupId = group, OwnerId = owner, RecipeId = _satay.Id, Day = day, Days = days, People = 4, Servings = 4, CreatedAt = DateTime.UtcNow };
            if (frozenIngredient is { } ingredient)
            {
                meal.Frozen.Add(new PlannedMealFrozen { IngredientId = ingredient });
            }

            database.PlannedMeals.Add(meal);
            return await database.SaveChangesAsync(Token);
        });

    // Moves the clock, and keeps the session alive: a member opens the app now and then.
    private async Task MoveToAsync(string utc)
    {
        var time = DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        _app.Clock.Advance(time - _app.Clock.GetUtcNow());
        await _app.WithDatabaseAsync(database => database.Sessions.ExecuteUpdateAsync(set => set.SetProperty(session => session.LastUsedAt, time.UtcDateTime), Token));
    }

    private Task RunAsync() => _app.Services.GetRequiredService<FreezerReminderService>().SendOnceAsync(Token);

    private Task<List<PushSubscription>> RowsAsync() =>
        _app.WithDatabaseAsync(database => database.PushSubscriptions.AsNoTracking().ToListAsync(Token));

    [Fact]
    public async Task AtTheTime_SendsOncePerDay_ThePortionsAndTheFrozenIngredients()
    {
        await _client.SubscribeAsync();
        // Day 4 of a meal of 6 December is tomorrow, and tomorrow's meal takes its chicken from the freezer.
        await AddMealAsync(Today.AddDays(-2), days: 4);
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));

        await MoveToAsync("2026-12-08T18:55:00Z");
        await RunAsync();
        Assert.Empty(_app.Push.Sent);

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();
        await RunAsync();

        var push = Assert.Single(_app.Push.Sent);
        Assert.Equal(Endpoint, push.Target.Endpoint);
        Assert.Equal("For tomorrow, move from the freezer to the fridge", push.Title);
        Assert.Equal($"{Name}: 4 portions\n{Name}: chicken thigh", push.Body);
        Assert.Equal(TimeSpan.FromHours(4), push.TimeToLive);

        // The next evening there is nothing to move for the 10th.
        await MoveToAsync("2026-12-09T19:00:00Z");
        await RunAsync();
        Assert.Single(_app.Push.Sent);
    }

    [Fact]
    public async Task ADeviceWithOnlyInvitationNotices_GetsNoReminder_AndOneWithBothStillDoes()
    {
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var invitesOnly = _app.ClientWithSession(await _app.SignInAsync(Mia, 2));
        await _client.SubscribeAsync(Subscription(Endpoint + "-both", invites: true));
        await invitesOnly.SubscribeAsync(InviteSubscription(Endpoint + "-invites"));
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));

        // The last run of the day: a device with only invitation notices is not due at any time of it.
        await MoveToAsync("2026-12-08T22:55:00Z");
        await RunAsync();

        Assert.Equal(Endpoint + "-both", Assert.Single(_app.Push.Sent).Target.Endpoint);
    }

    [Fact]
    public async Task NotesAndReadyToEatItems_GiveNoReminder()
    {
        await _client.SubscribeAsync();
        await _app.WithDatabaseAsync(async database =>
        {
            database.DayEntries.Add(new DayEntryRow { OwnerId = _mia, Day = Tomorrow, Text = "Takeaway", CreatedAt = DateTime.UtcNow });
            database.DayEntries.Add(new DayEntryRow { OwnerId = _mia, Day = Tomorrow, Text = "Frozen pizza", Count = 1, CreatedAt = DateTime.UtcNow });
            return await database.SaveChangesAsync(Token);
        });

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        Assert.Empty(_app.Push.Sent);
    }

    [Fact]
    public async Task NothingToMove_SendsNothing_AndTheDayIsDone()
    {
        await _client.SubscribeAsync();
        await AddMealAsync(Tomorrow);

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        // A meal added after the check of the day sends nothing that day.
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));
        await MoveToAsync("2026-12-08T19:05:00Z");
        await RunAsync();

        Assert.Empty(_app.Push.Sent);
        Assert.Equal(Today, Assert.Single(await RowsAsync()).CheckedOn);
    }

    [Fact]
    public async Task TwoPlans_AreNamed_InTheDevicesLanguage()
    {
        await _client.SubscribeAsync(Subscription(language: "nl"));
        var family = await CreateGroupAsync(_client, "Family");
        await AddMealAsync(Today.AddDays(-2), days: 4, group: family);
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(2));

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        var push = Assert.Single(_app.Push.Sent);
        Assert.Equal("Voor morgen, van de vriezer naar de koelkast", push.Title);
        // The ingredient has its Dutch name from the ingredient list.
        Assert.Equal($"Family:\n{Name}: 4 porties\nAlleen ik:\n{Name}: ui", push.Body);
    }

    [Fact]
    public async Task APlanTheMemberIsNotIn_SendsNothing()
    {
        await _client.SubscribeAsync();
        await _app.AddMemberAsync("Bas", "bas@example.com");
        var bas = _app.ClientWithSession(await _app.SignInAsync("bas@example.com"));
        var other = await CreateGroupAsync(bas, "Bas at home");
        await AddMealAsync(Tomorrow, group: other, frozenIngredient: Ingredient(0));

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        Assert.Empty(_app.Push.Sent);
    }

    [Fact]
    public async Task ARecipeThatIsADraftAgain_IsLeftOut()
    {
        await _client.SubscribeAsync();
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));
        await _app.WithDatabaseAsync(database => database.Recipes.ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.PublishedAt, (DateTime?)null), Token));

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        Assert.Empty(_app.Push.Sent);
    }

    [Fact]
    public async Task AGoneSubscription_IsDeleted()
    {
        await _client.SubscribeAsync();
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));
        _app.Push.Outcome = PushOutcome.Gone;

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task AFailedPush_IsTriedAgain_AtTheNextRun()
    {
        await _client.SubscribeAsync();
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));
        _app.Push.Outcome = PushOutcome.Failed;

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();
        _app.Push.Outcome = PushOutcome.Sent;
        await MoveToAsync("2026-12-08T19:05:00Z");
        await RunAsync();
        await RunAsync();

        Assert.Equal(2, _app.Push.Sent.Count);
        Assert.Equal(Today, Assert.Single(await RowsAsync()).CheckedOn);
    }

    [Fact]
    public async Task OneDevicesFailure_DoesNotStopTheOthers()
    {
        await _client.SubscribeAsync();
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var other = _app.ClientWithSession(await _app.SignInAsync(Mia, mailNumber: 2));
        await other.SubscribeAsync(Subscription(Endpoint + "-other"));
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));
        _app.Push.ThrowsFor = Endpoint;

        await MoveToAsync("2026-12-08T19:00:00Z");
        await RunAsync();

        Assert.Equal(Endpoint + "-other", Assert.Single(_app.Push.Sent).Target.Endpoint);
    }

    // Not used for too long, or started too long ago though used just now.
    [Theory]
    [InlineData(181, 181)]
    [InlineData(365, 0)]
    public async Task ASessionThatEndedOfAge_GetsNothing(int startedDaysAgo, int usedDaysAgo)
    {
        await _client.SubscribeAsync();
        await AddMealAsync(Tomorrow, frozenIngredient: Ingredient(0));
        await MoveToAsync("2026-12-08T19:00:00Z");
        var now = _app.Clock.GetUtcNow().UtcDateTime;
        var (started, used) = (now.AddDays(-startedDaysAgo), now.AddDays(-usedDaysAgo));
        await _app.WithDatabaseAsync(database => database.Sessions.ExecuteUpdateAsync(set => set
            .SetProperty(session => session.CreatedAt, started)
            .SetProperty(session => session.LastUsedAt, used), Token));

        await RunAsync();

        Assert.Empty(_app.Push.Sent);
    }

    [Theory]
    // 28 March 2027, the clock skips from 02:00 to 03:00: a time in that hour is reached at 03:00 (01:00 UTC).
    [InlineData(2 * 60 + 30, "2027-03-28", "2027-03-28T00:55:00Z", "2027-03-28T01:00:00Z", "2027-03-28T01:05:00Z")]
    // The same evening, 20:00 is 18:00 UTC.
    [InlineData(20 * 60, "2027-03-28", "2027-03-28T17:55:00Z", "2027-03-28T18:00:00Z", "2027-03-28T19:00:00Z")]
    // 31 October 2027, 02:30 comes twice (00:30 and 01:30 UTC): one push.
    [InlineData(2 * 60 + 30, "2027-10-31", "2027-10-31T00:25:00Z", "2027-10-31T00:30:00Z", "2027-10-31T01:30:00Z")]
    public async Task OnADayTheClocksChange_OnePushAtTheLocalTime(int minutes, string day, string before, string at, string later)
    {
        await _client.SubscribeAsync(Subscription(minutes: minutes));
        await AddMealAsync(DateOnly.Parse(day, CultureInfo.InvariantCulture).AddDays(1), frozenIngredient: Ingredient(0));

        await MoveToAsync(before);
        await RunAsync();
        // The check of the evening before may be done already: only this day's push counts.
        _app.Push.Sent.Clear();

        await MoveToAsync(at);
        await RunAsync();
        Assert.Single(_app.Push.Sent);

        await MoveToAsync(later);
        await RunAsync();
        Assert.Single(_app.Push.Sent);
    }
}
