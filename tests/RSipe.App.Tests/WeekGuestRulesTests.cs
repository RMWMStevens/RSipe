using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

// The guest rules a week plan meal keeps: who reads them, what a save takes, what reaches a log, and a replaced ingredient.
public sealed class WeekGuestRulesTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _group;
    private int _mushrooms;
    private RecipeDetails _satay = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        var bas = await _app.AddMemberAsync("Bas", Bas);
        await _app.AddMemberAsync("Cleo", Cleo);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _group = await CreateGroupAsync(_mia, "Home");
        // Bas is invited only.
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, _group, bas, Token)).StatusCode);
        _satay = await PublishedRecipeAsync(_mia);
        _mushrooms = await _app.IngredientIdAsync("champignons");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static GuestRules Guests(DietLevel? diet, Allergens allergens, params int[] without) =>
        new(diet, allergens, [.. without.Select(id => new IngredientName(id, null, null, null, null))]);

    private WeekMealRequest Meal(GuestRules? guests, int day = 0, int days = 1) =>
        Request(_group, _satay.Id, Today.AddDays(day), days) with { Guests = guests };

    private static async Task<WeekMeal> ReadAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(WeekPaths.Meal(id), RSipeJsonContext.Default.WeekMeal, Token))!;

    private static void AssertGuests(WeekMeal meal, DietLevel? diet, Allergens allergens, params int[] without)
    {
        Assert.NotNull(meal.Guests);
        Assert.Equal((diet, allergens), (meal.Guests.Diet, meal.Guests.Allergens));
        Assert.Equal(without, meal.Guests.Without.Select(ingredient => ingredient.Id));
    }

    [Fact]
    public async Task Guests_AreReadByListAndById_KeptByAChangeWithout_AndClearedByNone()
    {
        var meal = await AddAsync(_mia, Meal(Guests(DietLevel.Vegan, Allergens.Milk, _mushrooms)));

        AssertGuests(meal, DietLevel.Vegan, Allergens.Milk, _mushrooms);
        AssertGuests(Assert.Single(await ListAsync(_mia, _group)), DietLevel.Vegan, Allergens.Milk, _mushrooms);
        var read = await ReadAsync(_mia, meal.Id);
        AssertGuests(read, DietLevel.Vegan, Allergens.Milk, _mushrooms);
        Assert.Equal("champignons", Assert.Single(read.Guests!.Without).NameNl);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, meal.Id, Meal(null, days: 2))).StatusCode);
        var kept = await ReadAsync(_mia, meal.Id);
        Assert.Equal(2, kept.Days);
        AssertGuests(kept, DietLevel.Vegan, Allergens.Milk, _mushrooms);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, meal.Id, Meal(GuestRules.None))).StatusCode);
        Assert.Null((await ReadAsync(_mia, meal.Id)).Guests);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.PlannedMealGuestIngredients.CountAsync(Token)));
    }

    [Fact]
    public async Task InvalidGuests_Give400_AndChangeNothing()
    {
        var meal = await AddAsync(_mia, Meal(Guests(DietLevel.Vegan, Allergens.None)));
        GuestRules[] invalid =
        [
            Guests(DietLevel.Meat, Allergens.None),
            Guests(null, Allergens.None, 999999),
            // A body without the list of ingredients.
            new(DietLevel.Fish, Allergens.None, null!),
        ];

        foreach (var guests in invalid)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, Meal(guests, day: 1))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(_mia, meal.Id, Meal(guests, days: 2))).StatusCode);
        }

        var stored = Assert.Single(await ListAsync(_mia, _group));
        Assert.Equal(1, stored.Days);
        AssertGuests(stored, DietLevel.Vegan, Allergens.None);
    }

    [Fact]
    public async Task ReadById_AnInvitedPersonAndAnOutsider_GetNotFound()
    {
        var meal = await AddAsync(_mia, Meal(Guests(DietLevel.Vegan, Allergens.None)));

        Assert.Equal(HttpStatusCode.NotFound, (await _bas.GetAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
    }

    [Fact]
    public async Task ASecondAdd_Answers409_AndLeavesTheStoredRules()
    {
        var meal = await AddAsync(_mia, Meal(Guests(DietLevel.Vegan, Allergens.None)));

        var second = await PostAsync(_mia, Meal(Guests(DietLevel.Fish, Allergens.Milk, _mushrooms)));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        AssertGuests((await second.Content.ReadFromJsonAsync(RSipeJsonContext.Default.WeekMeal, Token))!, DietLevel.Vegan, Allergens.None);
        AssertGuests(await ReadAsync(_mia, meal.Id), DietLevel.Vegan, Allergens.None);
    }

    [Fact]
    public async Task AnIngredientOfTheGuestRules_NeedsAReplacement_WhichTakesItsPlaceOnce()
    {
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var lovage = await _app.AddIngredientAsync("lavas", "lovage", verified: true);
        var yarrow = await _app.AddIngredientAsync("duizendblad", "yarrow", verified: true);
        var one = await AddAsync(_mia, Meal(Guests(null, Allergens.None, lovage)));
        var both = await AddAsync(_mia, Meal(Guests(null, Allergens.None, lovage, yarrow), day: 1));

        var without = await admin.RemoveAsync(lovage);

        Assert.Equal(["Required"], (await RecipeApiKit.ErrorsAsync(without))["replaceWith"]);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.RemoveAsync(lovage, yarrow)).StatusCode);
        AssertGuests(await ReadAsync(_mia, one.Id), null, Allergens.None, yarrow);
        AssertGuests(await ReadAsync(_mia, both.Id), null, Allergens.None, yarrow);
    }

    // An unchecked ingredient that only a draft of Mia's has: Bas may not see it, so what he reads and saves lacks it.
    [Fact]
    public async Task AGuestIngredientTheCallerMayNotSee_IsNotNamed_AndTheirSaveKeepsIt()
    {
        await GroupKit.AcceptAsync(_bas, _group, Token);
        var lovage = await _app.AddIngredientAsync("lavas", "lovage");
        await ShareKit.CreateDraftAsync(_mia, RecipeApiKit.Draft("Lovage soup") with
        {
            Ingredients = [new RecipeIngredientSave(1m, Unit.Piece, null, "lavas", "nl", null, null, false)],
        });
        var both = await AddAsync(_mia, Meal(Guests(DietLevel.Vegan, Allergens.None, lovage)));
        var only = await AddAsync(_mia, Meal(Guests(null, Allergens.None, lovage), day: 1));

        AssertGuests(await ReadAsync(_bas, both.Id), DietLevel.Vegan, Allergens.None);
        Assert.Null((await ReadAsync(_bas, only.Id)).Guests);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_bas, both.Id, Meal(GuestRules.None))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_bas, only.Id, Meal(null, day: 1, days: 2))).StatusCode);

        AssertGuests(await ReadAsync(_mia, both.Id), null, Allergens.None, lovage);
        AssertGuests(await ReadAsync(_mia, only.Id), null, Allergens.None, lovage);
    }

    [Fact]
    public async Task Guests_SavedReadAndRejected_LogNothingOfTheRules()
    {
        var meal = await AddAsync(_mia, Meal(Guests(DietLevel.Vegan, Allergens.Milk | Allergens.Gluten, _mushrooms)));
        await ListAsync(_mia, _group);
        await ReadAsync(_mia, meal.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(_mia, Meal(Guests(DietLevel.Vegetarian, Allergens.Milk, _mushrooms)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, meal.Id, Meal(Guests(DietLevel.Vegetarian, Allergens.Eggs, _mushrooms)))).StatusCode);

        var rejected = await PutAsync(_mia, meal.Id, Meal(Guests(DietLevel.Meat, Allergens.Milk, _mushrooms)));

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var lines = _app.Logs.Lines;
        foreach (var secret in new[] { "Vegan", "Vegetarian", "Meat", "Milk", "Gluten", "Eggs", "champignons", "mushrooms" })
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }

        Assert.Contains(lines, line => line.Contains("Week plan: call rejected, the guests is not valid", StringComparison.Ordinal));
    }
}
