using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

// The week plan API at /api/v1/week/meals: adding, listing, editing and deleting a meal, and what the server refuses.
public sealed class WeekApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private RecipeDetails _satay = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _satay = await PublishedRecipeAsync(_mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Create_OnTheOnlyMePlan_ReturnsTheMeal_AndTheListShowsIt()
    {
        var meal = await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(1), days: 4, people: 3, servings: 12));

        Assert.Equal((null, _satay.Id, Today.AddDays(1), 4, 3, 12m), (meal.GroupId, meal.RecipeId, meal.Day, meal.Days, meal.People, meal.Servings));
        Assert.Equal([meal.Id], (await ListAsync(_mia, null)).Select(row => row.Id));
    }

    [Fact]
    public async Task Create_WithoutASession_Returns401()
    {
        var response = await PostAsync(_app.CreateClient(), Request(null, _satay.Id));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(0, 4, 4)]
    [InlineData(8, 4, 4)]
    [InlineData(1, 0, 4)]
    [InlineData(1, 51, 4)]
    [InlineData(1, 4, 0)]
    [InlineData(1, 4, 1001)]
    public async Task Create_ABrokenField_Returns400(int days, int people, int servings)
    {
        var response = await PostAsync(_mia, Request(null, _satay.Id, days: days, people: people, servings: servings));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ListAsync(_mia, null));
    }

    [Fact]
    public async Task Create_ADayFarFromToday_Returns400()
    {
        var far = Today.AddDays(WeekRules.WindowDays + 1);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, Request(null, _satay.Id, far))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(_mia, Request(null, _satay.Id, Today.AddDays(WeekRules.WindowDays)))).StatusCode);
    }

    [Fact]
    public async Task Create_ADraft_ASomeoneElsesDraft_AndAMissingRecipe_Return400()
    {
        var draft = await RecipeApiKit.CreateAsync(_mia, RecipeApiKit.Draft("Half done"));
        await _app.AddMemberAsync("Bas", "bas@example.com");
        var bas = _app.ClientWithSession(await _app.SignInAsync("bas@example.com"));

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, Request(null, draft.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(bas, Request(null, draft.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, Request(null, 9999))).StatusCode);
    }

    [Fact]
    public async Task Create_APlanFullOfPastMeals_Returns409_WhateverDayTheNewMealHas()
    {
        await FillPlanAsync(Today.AddDays(-30));

        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(_mia, Request(null, _satay.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync(_mia, Request(null, _satay.Id, Today.AddDays(-100)))).StatusCode);

        // The cap is per plan: the full "Only me" plan leaves a group's plan open.
        var group = await CreateGroupAsync(_mia, "Home");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(_mia, Request(group, _satay.Id))).StatusCode);
    }

    [Fact]
    public async Task Create_TheSameRecipeOnTheSameStartDay_Returns409WithTheMeal_AndAddsNone()
    {
        var first = await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(1), people: 3, servings: 6));

        var response = await PostAsync(_mia, Request(null, _satay.Id, Today.AddDays(1), days: 3, people: 5, servings: 10));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var answered = (await response.Content.ReadFromJsonAsync(RSipe.Lib.RSipeJsonContext.Default.WeekMeal, Token))!;
        Assert.Equal((first.Id, first.Day, 1, 3, 6m), (answered.Id, answered.Day, answered.Days, answered.People, answered.Servings));
        Assert.Equal([first.Id], (await ListAsync(_mia, null)).Select(meal => meal.Id));
    }

    [Fact]
    public async Task Create_TheSameRecipeOnAnotherDay_AnotherPlan_OrByAnotherMember_StillAdds()
    {
        await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(1)));
        var group = await CreateGroupAsync(_mia, "Home");
        await _app.AddMemberAsync("Bas", "bas@example.com");
        var bas = _app.ClientWithSession(await _app.SignInAsync("bas@example.com"));

        Assert.Equal(HttpStatusCode.Created, (await PostAsync(_mia, Request(null, _satay.Id, Today.AddDays(2)))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(_mia, Request(group, _satay.Id, Today.AddDays(1)))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(bas, Request(null, _satay.Id, Today.AddDays(1)))).StatusCode);
        Assert.Equal(2, (await ListAsync(_mia, null)).Length);
    }

    [Fact]
    public async Task Create_ADuplicateInAFullPlan_AnswersWithTheMeal_NotThatThePlanIsFull()
    {
        var first = await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(1)));
        await FillPlanAsync(Today.AddDays(-30));

        var response = await PostAsync(_mia, Request(null, _satay.Id, Today.AddDays(1)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(first.Id, (await response.Content.ReadFromJsonAsync(RSipe.Lib.RSipeJsonContext.Default.WeekMeal, Token))!.Id);
    }

    [Fact]
    public async Task Create_WithoutTheListOfTickedIngredients_Returns400()
    {
        var response = await _mia.PostAsync(WeekPaths.Meals, new StringContent($$"""{"groupId":null,"recipeId":{{_satay.Id}},"day":"{{Today:yyyy-MM-dd}}","days":1,"people":2,"servings":2}""", System.Text.Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_ARangeAtTheStartOfTime_Returns400()
    {
        var response = await _mia.GetAsync($"{WeekPaths.Meals}?from=0001-01-01&to=0001-01-02", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // PlanMax meals of the owner of the "Only me" plan, one day long, on the given day.
    private Task FillPlanAsync(DateOnly day) =>
        _app.WithDatabaseAsync(async database =>
        {
            var owner = await database.Users.Select(user => user.Id).FirstAsync(Token);
            database.PlannedMeals.AddRange(Enumerable.Range(0, WeekRules.PlanMax).Select(_ => new PlannedMeal
            {
                OwnerId = owner,
                RecipeId = _satay.Id,
                Day = day,
                Days = 1,
                People = 1,
                Servings = 1,
                CreatedAt = DateTime.UtcNow,
            }));
            await database.SaveChangesAsync(Token);
            return 0;
        });

    [Fact]
    public async Task Create_FrozenIngredients_KeepsOnlyTheOnesTheRecipeHas()
    {
        var chicken = _satay.Ingredients[0].Ingredient.Id;
        var onion = _satay.Ingredients[2].Ingredient.Id;

        var meal = await AddAsync(_mia, Request(null, _satay.Id, frozen: [onion, chicken, 99999, chicken]));

        Assert.Equal(new[] { chicken, onion }.Order(), meal.FrozenIngredientIds);
    }

    [Fact]
    public async Task Update_ChangesTheFields_ReplacesTheFrozenIngredients_AndKeepsThePlanAndRecipe()
    {
        var chicken = _satay.Ingredients[0].Ingredient.Id;
        var salt = _satay.Ingredients[3].Ingredient.Id;
        var meal = await AddAsync(_mia, Request(null, _satay.Id, frozen: [chicken]));

        var response = await PutAsync(_mia, meal.Id, Request(7, 12345, Today.AddDays(2), 5, 2, 10, salt));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var edited = (await response.Content.ReadFromJsonAsync(RSipe.Lib.RSipeJsonContext.Default.WeekMeal, Token))!;
        Assert.Equal((meal.Id, (int?)null, _satay.Id, Today.AddDays(2), 5, 2, 10m), (edited.Id, edited.GroupId, edited.RecipeId, edited.Day, edited.Days, edited.People, edited.Servings));
        Assert.Equal([salt], edited.FrozenIngredientIds);
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.PlannedMealFrozen.CountAsync(Token)));
    }

    [Fact]
    public async Task Update_ABrokenField_Returns400_AndKeepsTheMeal()
    {
        var meal = await AddAsync(_mia, Request(null, _satay.Id));

        Assert.Equal(HttpStatusCode.BadRequest, (await PutAsync(_mia, meal.Id, Request(null, _satay.Id, days: 9))).StatusCode);

        Assert.Equal(1, Assert.Single(await ListAsync(_mia, null)).Days);
    }

    [Fact]
    public async Task Delete_RemovesTheMeal_AndItsFrozenIngredients()
    {
        var meal = await AddAsync(_mia, Request(null, _satay.Id, frozen: [_satay.Ingredients[0].Ingredient.Id]));

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);

        Assert.Empty(await ListAsync(_mia, null));
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.PlannedMealFrozen.CountAsync(Token)));
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.DeleteAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
    }

    [Fact]
    public async Task List_ReturnsTheMealsThatCoverTheRange_OldestFirst_AndEachMealOnce()
    {
        var early = await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(-3), days: 5));
        var inside = await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(2)));
        var later = await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(1), days: 3));
        await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(-4), days: 4));
        await AddAsync(_mia, Request(null, _satay.Id, Today.AddDays(7)));

        var meals = await ListAsync(_mia, null);

        // The meal of 4 days that ended the day before the range and the one on the 8th day are out.
        Assert.Equal([early.Id, later.Id, inside.Id], meals.Select(meal => meal.Id));
    }

    [Theory]
    [InlineData("2026-12-08", "2026-12-07")]
    [InlineData("2026-12-08", "2027-03-01")]
    [InlineData("not-a-day", "2026-12-08")]
    public async Task List_ABrokenRange_Returns400(string from, string to)
    {
        var response = await _mia.GetAsync($"{WeekPaths.Meals}?from={from}&to={to}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
