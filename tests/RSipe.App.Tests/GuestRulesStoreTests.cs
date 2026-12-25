using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

/// <summary>The guest rules of the recipes the member opened with them, in memory.</summary>
public sealed class GuestRulesStoreTests
{
    private const string Filters = GuestRulesStore.FiltersMarker;

    private static readonly GuestRules Both = new(DietLevel.Vegan, Allergens.Milk, []);

    [Fact]
    public void ARecipeOpenedWithoutTheMarker_GetsNoRules()
    {
        var store = new GuestRulesStore();
        store.OpenFromFilters(3, Both);

        Assert.Null(store.RulesOf(3, null));
        Assert.Null(store.RulesOf(3, GuestRulesStore.MealMarker(7)));
        Assert.Null(store.RulesOf(4, Filters));
    }

    [Fact]
    public void Stop_RemovesOnlyThatRuleOfThatRecipe_UntilTheNextOpen_AndForgetClears()
    {
        var store = new GuestRulesStore();
        store.OpenFromFilters(3, Both);
        store.OpenFromFilters(4, Both);

        store.Stop(3, Filters, new GuestRules(null, Allergens.Milk, []));

        var stopped = store.RulesOf(3, Filters)!;
        Assert.Equal((DietLevel.Vegan, Allergens.None), (stopped.Diet, stopped.Allergens));
        Assert.Equal(Allergens.Milk, store.RulesOf(4, Filters)!.Allergens);

        store.OpenFromFilters(3, Both);
        Assert.Equal(Allergens.Milk, store.RulesOf(3, Filters)!.Allergens);

        store.Forget();
        Assert.Null(store.RulesOf(3, Filters));
        Assert.Null(store.RulesOf(4, Filters));
    }

    [Fact]
    public void MarkerOf_IsHowTheRecipeWasLastOpened_AndARenameKeepsItAndTheRules()
    {
        var store = new GuestRulesStore();
        store.OpenFromFilters(-1, Both);
        Assert.Null(store.MarkerOf(-1));

        store.Opened(-1, Filters);
        store.Rename(-1, 12);

        Assert.Equal((null, Filters), (store.MarkerOf(-1), store.MarkerOf(12)));
        Assert.Null(store.RulesOf(-1, Filters));
        Assert.Equal(DietLevel.Vegan, store.RulesOf(12, Filters)!.Diet);
        store.Opened(12, null);
        Assert.Null(store.MarkerOf(12));
    }

    [Fact]
    public void CheckedFor_SaysWhoseRulesTheyAre_AndWithPutsTheMarkerInAnAddress()
    {
        var store = new GuestRulesStore();
        store.OpenFromFilters(3, Both);
        var mine = CheckedFoodRules.None;

        var guests = store.CheckedFor(3, Filters, mine);

        Assert.Equal((DietLevel.Vegan, false), (guests.Guests!.Diet, guests.GuestsOfMeal));
        Assert.Same(mine, store.CheckedFor(3, null, mine));
        Assert.Equal("recipes/3?guests=1", GuestRulesStore.With("recipes/3", Filters));
        Assert.Equal("recipes/3?from=find&meal=7", GuestRulesStore.With("recipes/3?from=find", GuestRulesStore.MealMarker(7)));
        Assert.Equal("recipes/3", GuestRulesStore.With("recipes/3", null));
    }

    [Fact]
    public async Task LoadMealAsync_KeepsKnownRulesAndStops_WhenAReadFails_AndDropsThemWhenTheMealIsGone()
    {
        var server = new Answers();
        var week = new WeekApi(FakeFetch.Client(server), NullLogger<WeekApi>.Instance, RecipeKit.Status());
        var store = new GuestRulesStore();
        var marker = GuestRulesStore.MealMarker(7);
        var meal = new WeekMeal(7, null, 3, new DateOnly(2026, 12, 17), 1, 2, 2m, [], Guests: Both);

        server.Next = HttpStatusCode.InternalServerError;
        Assert.False(await store.LoadMealAsync(week, 3, 7));
        Assert.Null(store.RulesOf(3, marker));

        server.Next = HttpStatusCode.OK;
        server.Meal = meal;
        Assert.True(await store.LoadMealAsync(week, 3, 7));
        store.Stop(3, marker, new GuestRules(null, Allergens.Milk, []));
        Assert.True(store.CheckedFor(3, marker, CheckedFoodRules.None).GuestsOfMeal);

        server.Next = HttpStatusCode.InternalServerError;
        Assert.True(await store.LoadMealAsync(week, 3, 7));
        server.Next = HttpStatusCode.OK;
        Assert.True(await store.LoadMealAsync(week, 3, 7));
        Assert.Equal((DietLevel.Vegan, Allergens.None), (store.RulesOf(3, marker)!.Diet, store.RulesOf(3, marker)!.Allergens));

        server.Next = HttpStatusCode.NotFound;
        Assert.True(await store.LoadMealAsync(week, 3, 7));
        Assert.Null(store.RulesOf(3, marker));
    }

    private sealed class Answers : HttpMessageHandler
    {
        public HttpStatusCode Next { get; set; }

        public WeekMeal? Meal { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(Next)
            {
                Content = Next == HttpStatusCode.OK ? JsonContent.Create(Meal!, RSipeJsonContext.Default.WeekMeal) : null,
            });
    }
}
