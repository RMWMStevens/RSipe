using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

/// <summary>
/// How the client reads the two 409 answers of adding a meal (the recipe is planned that day already, or the plan is full), and
/// the Undo of a removed meal.
/// </summary>
public sealed class WeekApiClientTests
{
    private static readonly WeekMealRequest Request = new(null, 5, new DateOnly(2026, 12, 17), 1, 2, 2m, []);

    private static WeekApi Api(HttpResponseMessage answer) => Api(new FixedHandler(answer));

    private static WeekApi Api(FixedHandler handler) =>
        new(Support.FakeFetch.Client(handler), NullLogger<WeekApi>.Instance, Support.RecipeKit.Status());

    [Fact]
    public async Task CreateAsync_A409WithAMealAsJson_IsConflictWithTheMeal()
    {
        var meal = new WeekMeal(9, null, 5, new DateOnly(2026, 12, 17), 1, 2, 2m, []);
        var answer = new HttpResponseMessage(HttpStatusCode.Conflict) { Content = JsonContent.Create(meal, RSipeJsonContext.Default.WeekMeal) };

        var result = await Api(answer).CreateAsync(Request);

        Assert.Equal(ApiOutcome.Conflict, result.Outcome);
        // Not Assert.Equal on the records: they hold an array, which a record compares by reference.
        Assert.NotNull(result.Value);
        Assert.Equal(meal.Id, result.Value.Id);
        Assert.Equal(meal.Day, result.Value.Day);
    }

    [Fact]
    public async Task CreateAsync_A409WithAProblemBody_IsConflictWithoutAValue()
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"title":"The plan is full."}""", System.Text.Encoding.UTF8, "application/problem+json"),
        };

        var result = await Api(answer).CreateAsync(Request);

        Assert.Equal(ApiOutcome.Conflict, result.Outcome);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task CreateAsync_A409WithABrokenMealBody_IsFailed()
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent("{", System.Text.Encoding.UTF8, "application/json") };

        var result = await Api(answer).CreateAsync(Request);

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
    }

    [Fact]
    public async Task RestoreAsync_SendsEveryFieldOfTheMeal_AndRaisesRestored()
    {
        var meal = new WeekMeal(9, 3, 5, new DateOnly(2026, 12, 17), 4, 3, 12m, [7, 8], Guests: new GuestRules(DietLevel.Vegan, Allergens.Milk, []));
        var handler = new FixedHandler(new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(meal with { Id = 10 }, RSipeJsonContext.Default.WeekMeal) });
        var api = Api(handler);
        List<WeekMeal> restored = [];
        api.Restored += restored.Add;
        (int, int)? ids = null;

        var outcome = await api.RestoreAsync(meal, (before, now) => ids = (before, now));

        Assert.Equal(ApiOutcome.Ok, outcome);
        Assert.Equal((9, 10), ids);
        Assert.Same(meal, Assert.Single(restored));
        var sent = JsonSerializer.Deserialize(handler.Body!, RSipeJsonContext.Default.WeekMealRequest)!;
        Assert.Equal((meal.GroupId, meal.RecipeId, meal.Day, meal.Days, meal.People, meal.Servings), (sent.GroupId, sent.RecipeId, sent.Day, sent.Days, sent.People, sent.Servings));
        Assert.Equal(meal.FrozenIngredientIds, sent.FrozenIngredientIds);
        Assert.Equal((DietLevel.Vegan, Allergens.Milk), (sent.Guests?.Diet, sent.Guests?.Allergens));
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, true, ApiOutcome.Ok, 1)]
    [InlineData(HttpStatusCode.Conflict, false, ApiOutcome.Conflict, 0)]
    [InlineData(HttpStatusCode.BadRequest, false, ApiOutcome.Invalid, 0)]
    [InlineData(HttpStatusCode.InternalServerError, false, ApiOutcome.Failed, 0)]
    public async Task RestoreAsync_IsDoneOnlyWhenTheMealIsOnThePlan(HttpStatusCode status, bool mealInBody, ApiOutcome expected, int raised)
    {
        var meal = new WeekMeal(9, null, 5, new DateOnly(2026, 12, 17), 1, 2, 2m, []);
        var api = Api(new HttpResponseMessage(status) { Content = mealInBody ? JsonContent.Create(meal, RSipeJsonContext.Default.WeekMeal) : null });
        var count = 0;
        api.Restored += _ => count++;

        Assert.Equal(expected, await api.RestoreAsync(meal));
        Assert.Equal(raised, count);
    }

    private sealed class FixedHandler(HttpResponseMessage answer) : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return answer;
        }
    }
}
